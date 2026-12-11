using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;

namespace FDL
{
    public class FileFolderDialog
    {
        public string Title { get; set; } = "Select source directory";
        public string SelectButtonLabel { get; set; } = "Select";
        public string[] SelectedPaths { get; private set; } = Array.Empty<string>();

        private const int CustomSelectButtonId = 1001;

        // Builds the IFileOpenDialog, wires it up, and runs it modally
        public DialogResult ShowDialog(IWin32Window? owner = null)
        {
            var dialog = (IFileOpenDialog)new FileOpenDialogRCW();
            var customize = (IFileDialogCustomize)dialog;
            var events = new DialogEvents(SelectButtonLabel);
            uint cookie = 0;

            try
            {
                dialog.GetOptions(out uint options);
                options |= (uint)(FOS.FOS_ALLOWMULTISELECT | FOS.FOS_FORCEFILESYSTEM | FOS.FOS_NOVALIDATE);
                dialog.SetOptions(options);

                if (!string.IsNullOrEmpty(Title))
                    dialog.SetTitle(Title);

                // Add our custom "Select" button
                customize.AddPushButton(CustomSelectButtonId, SelectButtonLabel);

                dialog.Advise(events, out cookie);

                IntPtr hwndOwner = owner?.Handle ?? IntPtr.Zero;
                int hr = dialog.Show(hwndOwner);

                if (hr == 0 || events.ConfirmedPaths.Count > 0)
                {
                    SelectedPaths = events.ConfirmedPaths.ToArray();
                    return DialogResult.OK;
                }

                return DialogResult.Cancel;
            }
            finally
            {
                events.DisposeTimer();
                if (cookie != 0)
                    dialog.Unadvise(cookie);
                Marshal.ReleaseComObject(dialog);
            }
        }

        private class DialogEvents : IFileDialogEvents, IFileDialogControlEvents
        {
            public List<string> ConfirmedPaths { get; } = new List<string>();
            private readonly string _buttonText;
            private System.Windows.Forms.Timer? _layoutTimer;
            private IntPtr _hwndDialog = IntPtr.Zero;

            public DialogEvents(string buttonText)
            {
                _buttonText = buttonText;
            }

            public void DisposeTimer()
            {
                _layoutTimer?.Stop();
                _layoutTimer?.Dispose();
                _layoutTimer = null;
            }

            // Starts a 50ms polling timer that keeps the custom Select button positioned
            private void StartLayoutSync(IFileDialog pfd)
            {
                if (_hwndDialog == IntPtr.Zero && pfd is IOleWindow oleWindow)
                {
                    oleWindow.GetWindow(out _hwndDialog);
                }

                if (_hwndDialog == IntPtr.Zero) return;

                AdjustButtons();

                if (_layoutTimer == null)
                {
                    _layoutTimer = new System.Windows.Forms.Timer { Interval = 50 };
                    _layoutTimer.Tick += (s, e) => AdjustButtons();
                    _layoutTimer.Start();
                }
            }

            // Moves/resizes the custom Select button onto the dialog's footer button row
            private void AdjustButtons()
            {
                if (_hwndDialog == IntPtr.Zero || !IsWindow(_hwndDialog)) return;

                // Control ID 1 (IDOK) is the standard "Open" button
                IntPtr hwndOpenBtn = GetDlgItem(_hwndDialog, 1);
                // Find our custom "Select" button by its exact button caption
                IntPtr hwndSelectBtn = FindChildByText(_hwndDialog, _buttonText);

                if (hwndOpenBtn != IntPtr.Zero && hwndSelectBtn != IntPtr.Zero)
                {
                    // Hide the standard Open button
                    if (IsWindowVisible(hwndOpenBtn))
                        ShowWindow(hwndOpenBtn, SW_HIDE);

                    // Get the hidden Open button's exact coordinates relative to the dialog
                    GetWindowRect(hwndOpenBtn, out RECT openRect);
                    MapWindowPoints(IntPtr.Zero, _hwndDialog, ref openRect, 2);

                    int extraWidth = 80;
                    int targetLeft = openRect.Left - extraWidth;
                    int targetTop = openRect.Top;
                    int targetWidth = (openRect.Right - openRect.Left) + extraWidth;
                    int targetHeight = openRect.Bottom - openRect.Top;

                    // Check current position of Select button so we only move it if needed (even after resize!)
                    GetWindowRect(hwndSelectBtn, out RECT selRect);
                    MapWindowPoints(IntPtr.Zero, _hwndDialog, ref selRect, 2);

                    if (selRect.Left != targetLeft || (selRect.Right - selRect.Left) != targetWidth)
                    {
                        SetWindowPos(hwndSelectBtn, IntPtr.Zero, targetLeft, targetTop, targetWidth, targetHeight, SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                }
            }

            // Finds a child window by caption text (used to locate the footer buttons)
            private static IntPtr FindChildByText(IntPtr parent, string targetText)
            {
                IntPtr found = IntPtr.Zero;
                EnumChildWindows(parent, (hwnd, lParam) =>
                {
                    int len = GetWindowTextLength(hwnd);
                    if (len > 0)
                    {
                        var sb = new StringBuilder(len + 1);
                        GetWindowText(hwnd, sb, sb.Capacity);
                        // Strip '&' accelerator if Windows added one
                        string text = sb.ToString().Replace("&", "");
                        if (text.Equals(targetText, StringComparison.OrdinalIgnoreCase))
                        {
                            found = hwnd;
                            return false;
                        }
                    }
                    return true;
                }, IntPtr.Zero);
                return found;
            }

            // Captures the current selection using the first capture strategy that works
            private void CaptureSelection(IFileOpenDialog openDialog)
            {
                ConfirmedPaths.Clear();

              
                if (!TryCaptureFromFolderView(openDialog))
                {
                    CaptureFromDialogSelection(openDialog);
                }

               
                if (ConfirmedPaths.Count == 0)
                {
                    CaptureCurrentFolder(openDialog);
                }
            }

           
            // Capture via IFolderView2; sees Ctrl-clicked mixed file+folder selections
            private bool TryCaptureFromFolderView(IFileOpenDialog openDialog)
            {
                var provider = openDialog as IServiceProvider;
                if (provider == null) return false;

                
                var sidSFolderView = new Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE");
                var iidIFolderView2 = new Guid("1AF3A467-214F-4298-908E-06B03E0B39F9");

                object? viewObj = null;
                try
                {
                    viewObj = provider.QueryService(ref sidSFolderView, ref iidIFolderView2);
                    if (viewObj == null) return false;

                    var folderView = (IFolderView2)viewObj;

                   
                    int hr = folderView.GetSelection(true, out IShellItemArray selection);
                    if (hr != 0 || selection == null) return false;

                    selection.GetCount(out uint count);
                    for (uint i = 0; i < count; i++)
                    {
                        selection.GetItemAt(i, out IShellItem item);
                        if (item == null) continue;
                        item.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out string path);
                        if (!string.IsNullOrEmpty(path))
                        {
                            ConfirmedPaths.Add(path);
                        }
                        Marshal.ReleaseComObject(item);
                    }

                    return ConfirmedPaths.Count > 0;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"TryCaptureFromFolderView failed: {ex.Message}");
                    return false;
                }
                finally
                {
                    if (viewObj != null)
                    {
                        try { Marshal.ReleaseComObject(viewObj); } catch { }
                    }
                }
            }

            // Fallback 1: reads the dialog's own selection via GetSelectedItems
            private void CaptureFromDialogSelection(IFileOpenDialog openDialog)
            {
                openDialog.GetSelectedItems(out IShellItemArray items);
                if (items == null) return;

                items.GetCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    items.GetItemAt(i, out IShellItem item);
                    item.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out string path);
                    if (!string.IsNullOrEmpty(path))
                    {
                        ConfirmedPaths.Add(path);
                    }
                }
            }

            // Fallback 2: last resort, uses the dialog's current folder when nothing is captured
            private void CaptureCurrentFolder(IFileOpenDialog openDialog)
            {
                openDialog.GetFolder(out IShellItem currentFolder);
                if (currentFolder == null) return;

                currentFolder.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out string folderPath);
                if (!string.IsNullOrEmpty(folderPath))
                {
                    ConfirmedPaths.Add(folderPath);
                }
            }

            // Custom Select button handler: capture selection, then close the dialog
            public int OnButtonClicked(IFileDialogCustomize pfdc, int dwIDCtl)
            {
                if (dwIDCtl == CustomSelectButtonId)
                {
                    var openDialog = (IFileOpenDialog)pfdc;
                    CaptureSelection(openDialog);
                    openDialog.Close(0);
                }
                return 0;
            }

            // Enter/double-click OK handler: capture selection, then close the dialog
            public int OnFileOk(IFileDialog pfd)
            {
                CaptureSelection((IFileOpenDialog)pfd);
                return 0;
            }

            // Navigation/selection change hook; used to keep the button layout in sync
            public int OnFolderChange(IFileDialog pfd)
            {
                StartLayoutSync(pfd);
                return 0;
            }

            public int OnSelectionChange(IFileDialog pfd)
            {
                StartLayoutSync(pfd);
                return 0;
            }

            public int OnFolderChanging(IFileDialog pfd, IShellItem psiFolder) => 0;
            public int OnShareViolation(IFileDialog pfd, IShellItem psi, out int pResponse) { pResponse = 0; return 0; }
            public int OnTypeChange(IFileDialog pfd) => 0;
            public int OnOverwrite(IFileDialog pfd, IShellItem psi, out int pResponse) { pResponse = 0; return 0; }
            public int OnItemSelected(IFileDialogCustomize pfdc, int dwIDCtl, int dwIDItem) => 0;
            public int OnCheckButtonToggled(IFileDialogCustomize pfdc, int dwIDCtl, bool bChecked) => 0;
            public int OnControlActivating(IFileDialogCustomize pfdc, int dwIDCtl) => 0;
        }

        #region Win32 API & COM Interfaces
        // Win32 show/position flags used when relocating the custom button
        private const int SW_HIDE = 0;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        // Win32 window rectangle used by GetWindowRect/MapWindowPoints
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        // Callback signature for EnumChildWindows
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // Gets the handle of a dialog child control by control ID
        [DllImport("user32.dll")]
        private static extern IntPtr GetDlgItem(IntPtr hDlg, int nIDDlgItem);

        // True if hWnd is a valid window handle
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        // True if the window is currently visible
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        // Character count of the window caption
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        // Reads the window caption text
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        // Walks every child window of hwndParent
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumChildWindows(IntPtr hwndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
        // Shows/hides a window (SW_HIDE)
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        // Screen rectangle of a window
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        // Converts points/rect between window coordinate spaces
        [DllImport("user32.dll")]
        private static extern int MapWindowPoints(IntPtr hWndFrom, IntPtr hWndTo, ref RECT lpPoints, uint cPoints);
        // Moves/resizes a window (used to place the custom Select button)
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        // Gives access to the dialog's raw HWND
        [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOleWindow
        {
            void GetWindow(out IntPtr phwnd);
            void ContextSensitiveHelp([MarshalAs(UnmanagedType.Bool)] bool fEnterMode);
        }
        // RCW for the CLSID_FileOpenDialog coclass — the actual dialog object
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7"), ClassInterface(ClassInterfaceType.None)]
        private class FileOpenDialogRCW { }
        // Base vtable of the Vista+ file dialog (Show, Advise, options)
        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr hwndOwner);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IFileDialogEvents pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }
        // Open-dialog extensions: GetResults / GetSelectedItems
        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog : IFileDialog
        {
            [PreserveSig] new int Show(IntPtr hwndOwner);
            new void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            new void SetFileTypeIndex(uint iFileType);
            new void GetFileTypeIndex(out uint piFileType);
            new void Advise(IFileDialogEvents pfde, out uint pdwCookie);
            new void Unadvise(uint dwCookie);
            new void SetOptions(uint fos);
            new void GetOptions(out uint pfos);
            new void SetDefaultFolder(IShellItem psi);
            new void SetFolder(IShellItem psi);
            new void GetFolder(out IShellItem ppsi);
            new void GetCurrentSelection(out IShellItem ppsi);
            new void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            new void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            new void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            new void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            new void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            new void GetResult(out IShellItem ppsi);
            new void AddPlace(IShellItem psi, int fdap);
            new void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            new void Close(int hr);
            new void SetClientGuid(ref Guid guid);
            new void ClearClientData();
            new void SetFilter(IntPtr pFilter);
            void GetResults(out IShellItemArray ppenum);
            void GetSelectedItems(out IShellItemArray ppsai);
        }
        // Lets us add the custom Select button and other customize controls
        [ComImport, Guid("e6fdd21a-163f-4975-9c8c-a69f1ba37034"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialogCustomize
        {
            void EnableOpenDropDown(int dwIDCtl);
            void AddMenu(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void AddPushButton(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void AddComboBox(int dwIDCtl);
            void AddRadioButtonList(int dwIDCtl);
            void AddCheckButton(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel, bool bChecked);
            void AddEditBox(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void AddSeparator(int dwIDCtl);
            void AddText(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetControlLabel(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetControlState(int dwIDCtl, out int pdwState);
            void SetControlState(int dwIDCtl, int dwState);
            void GetEditBoxText(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] out string ppszText);
            void SetEditBoxText(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void GetCheckButtonState(int dwIDCtl, out bool pbChecked);
            void SetCheckButtonState(int dwIDCtl, bool bChecked);
            void AddControlItem(int dwIDCtl, int dwIDItem, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void RemoveControlItem(int dwIDCtl, int dwIDItem);
            void RemoveAllControlItems(int dwIDCtl);
            void GetControlItemState(int dwIDCtl, int dwIDItem, out int pdwState);
            void SetControlItemState(int dwIDCtl, int dwIDItem, int dwState);
            void GetSelectedControlItem(int dwIDCtl, out int pdwIDItem);
            void SetSelectedControlItem(int dwIDCtl, int dwIDItem);
            void StartVisualGroup(int dwIDCtl, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void EndVisualGroup();
            void MakeProminent(int dwIDCtl);
            void SetControlItemText(int dwIDCtl, int dwIDItem, [MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        }
        // Dialog lifecycle events: OK, folder change, selection change
        [ComImport, Guid("973510DB-7D7F-452B-8975-74A85828D354"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialogEvents
        {
            [PreserveSig] int OnFileOk(IFileDialog pfd);
            [PreserveSig] int OnFolderChanging(IFileDialog pfd, IShellItem psiFolder);
            [PreserveSig] int OnFolderChange(IFileDialog pfd);
            [PreserveSig] int OnSelectionChange(IFileDialog pfd);
            [PreserveSig] int OnShareViolation(IFileDialog pfd, IShellItem psi, out int pResponse);
            [PreserveSig] int OnTypeChange(IFileDialog pfd);
            [PreserveSig] int OnOverwrite(IFileDialog pfd, IShellItem psi, out int pResponse);
        }
        // Custom-control events: our Select button click
        [ComImport, Guid("36116642-D713-4b97-9B83-7484A9D00433"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialogControlEvents
        {
            [PreserveSig] int OnItemSelected(IFileDialogCustomize pfdc, int dwIDCtl, int dwIDItem);
            [PreserveSig] int OnButtonClicked(IFileDialogCustomize pfdc, int dwIDCtl);
            [PreserveSig] int OnCheckButtonToggled(IFileDialogCustomize pfdc, int dwIDCtl, bool bChecked);
            [PreserveSig] int OnControlActivating(IFileDialogCustomize pfdc, int dwIDCtl);
        }
        // One shell item; GetDisplayName gives its filesystem path
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(SIGDN sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }
        // Collection of shell items (the current selection)
        [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetPropertyStore(int flags, ref Guid riid, out IntPtr ppv);
            void GetPropertyDescriptionList(IntPtr keyType, ref Guid riid, out IntPtr ppv);
            void GetAttributes(int AttribFlags, uint sfgaoMask, out uint psfgaoAttribs);
            void GetCount(out uint pdwNumItems);
            void GetItemAt(uint dwIndex, out IShellItem ppsi);
            void EnumItems(out IntPtr ppenumShellItems);
        }
      
        // QueryService hook used to reach IFolderView2 from the dialog
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider
        {
            [return: MarshalAs(UnmanagedType.IUnknown)]
            object QueryService(ref Guid guidService, ref Guid riid);
        }
        
        // Explorer folder view: view mode, items, selection
        [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFolderView
        {
            void GetCurrentViewMode(out uint pfViewMode);
            void SetCurrentViewMode(uint fViewMode);
            void GetFolder(ref Guid riid, out IntPtr ppv);
            void Item(int iItem, ref Guid riid, out IntPtr ppv);
            void ItemCount(uint uFlags, out int pcItems);
            void Items(uint uFlags, ref Guid riid, out IntPtr ppv);
            void GetSelectionMarkedItem(out int piItem);
            void GetFocusedItem(out int piItem);
            void GetItemPosition(IntPtr pidl, out IntPtr ppt);
            void GetSpacing(out IntPtr ppt);
            void GetDefaultSpacing(out IntPtr ppt);
            void GetAutoArrange();
            void SelectItem(int iItem, uint dwFlags);
            void SelectAndPositionItems(int cItems, IntPtr apidl, IntPtr apt, uint dwFlags);
        }
       
        // Adds GetSelection — sees Ctrl-clicked mixed file+folder picks
        [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFolderView2 : IFolderView
        {
            
            new void GetCurrentViewMode(out uint pfViewMode);
            new void SetCurrentViewMode(uint fViewMode);
            new void GetFolder(ref Guid riid, out IntPtr ppv);
            new void Item(int iItem, ref Guid riid, out IntPtr ppv);
            new void ItemCount(uint uFlags, out int pcItems);
            new void Items(uint uFlags, ref Guid riid, out IntPtr ppv);
            new void GetSelectionMarkedItem(out int piItem);
            new void GetFocusedItem(out int piItem);
            new void GetItemPosition(IntPtr pidl, out IntPtr ppt);
            new void GetSpacing(out IntPtr ppt);
            new void GetDefaultSpacing(out IntPtr ppt);
            new void GetAutoArrange();
            new void SelectItem(int iItem, uint dwFlags);
            new void SelectAndPositionItems(int cItems, IntPtr apidl, IntPtr apt, uint dwFlags);
            void SetGroupBy(ref Guid pKey, [MarshalAs(UnmanagedType.Bool)] bool fAscending);
            void GetGroupBy(out Guid pKey, out int pfAscending);
            void SetViewProperty(IntPtr pidl, ref Guid propkey, IntPtr propvar);
            void GetViewProperty(IntPtr pidl, ref Guid propkey, out IntPtr ppropvar);
            void SetTileViewProperties(IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszPropList);
            void SetExtendedTileViewProperties(IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszPropList);
            void SetText(uint iType, [MarshalAs(UnmanagedType.LPWStr)] string pwszText);
            void SetCurrentFolderFlags(uint dwMask, uint dwFlags);
            void GetCurrentFolderFlags(out uint pdwFlags);
            void GetSortColumnCount(out int pcColumns);
            void SetSortColumns(IntPtr rgSortColumns, int cColumns);
            void GetSortColumns(IntPtr rgSortColumns, int cColumns);
            void GetItem(int iItem, ref Guid riid, out IntPtr ppv);
            void GetVisibleItem(int iStart, [MarshalAs(UnmanagedType.Bool)] bool fPrevious, out int piItem);
            void GetSelectedItem(int iStart, out int piItem);
            [PreserveSig] int GetSelection([MarshalAs(UnmanagedType.Bool)] bool fNoneImpliesFolder, out IShellItemArray ppsia);
            void GetSelectionState(IntPtr pidl, out uint pdwFlags);
            void InvokeVerbOnSelection([MarshalAs(UnmanagedType.LPStr)] string pszVerb);
            void SetViewModeAndIconSize(uint uViewMode, int iImageSize);
            void GetViewModeAndIconSize(out uint puViewMode, out int piImageSize);
            void SetGroupSubsetCount(uint cVisibleRows);
            void GetGroupSubsetCount(out uint pcVisibleRows);
            void SetRedraw([MarshalAs(UnmanagedType.Bool)] bool fRedrawOn);
            void IsMoveInSameFolder();
            void DoRename();
        }
        // Display-name format for GetDisplayName (FILESYSPATH)
        private enum SIGDN : uint
        {
            SIGDN_FILESYSPATH = 0x80058000
        }
        // File-open dialog option flags
        [Flags]
        private enum FOS : uint
        {
            FOS_NOVALIDATE = 0x00000100,
            FOS_ALLOWMULTISELECT = 0x00000200,
            FOS_FORCEFILESYSTEM = 0x00000040
        }
        #endregion
    }
}