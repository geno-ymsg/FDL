# FileFolderDialog — File & Folder Picker for C# WinForms

A standalone, zero-dependency C# WinForms wrapper around the Windows COM `IFileOpenDialog` interface. It displays **both files and folders** in a standard Explorer dialog, hides the default **Open** button, and replaces it with a wide **Select** button aligned next to **Cancel**.

Current status (2026-12-11): Ctrl-click mixed file+folder selection works — resolved via the layered capture strategy below. Builds clean: 0 warnings / 0 errors.

## Features
- Select **single folders**, **multiple folders**, **files**, or **any combination** — including Ctrl-clicked mixed file+folder selections.
- Clicking **Select** on a single highlighted folder returns that folder's path instead of opening it.
- Double-clicking a folder navigates inside as normal.
- If nothing is highlighted when **Select** is clicked, it returns the currently open directory path.
- Automatically hides the standard **Open** button and keeps the custom **Select** button aligned and widened even when resized.

## How It Works

### COM bootstrap
`ShowDialog` creates the dialog with `new FileOpenDialogRCW()` cast to `IFileOpenDialog`, then:
1. Reads current options and ORs in `FOS_ALLOWMULTISELECT | FOS_FORCEFILESYSTEM | FOS_NOVALIDATE`.
2. Sets the title bar text (`Title` property).
3. Adds the custom push button via `IFileDialogCustomize.AddPushButton(1001, SelectButtonLabel)`.
4. Hooks `DialogEvents` with `Advise` to capture the selection and keep the button layout in sync.
5. Runs `Show` modally; returns `DialogResult.OK` when the HRESULT is 0 or paths were captured, otherwise `Cancel`.

The `finally` block stops the layout timer, unadvises, and releases the RCW.

### Selection capture chain (three strategies, first win)
`CaptureSelection` tries each strategy in order and keeps the first that yields paths:

| # | Strategy | Mechanism | What it catches |
|---|----------|-----------|-----------------|
| 1 | `TryCaptureFromFolderView` | `IServiceProvider.QueryService(SID_SFolderView, IID_IFolderView2)` → `IFolderView2.GetSelection(true)` | Ctrl-clicked mixed file+folder selections (the reason IFolderView2 exists) |
| 2 | `CaptureFromDialogSelection` | `IFileOpenDialog.GetSelectedItems` | plain multi-select when the folder view reports nothing |
| 3 | `CaptureCurrentFolder` | `IFileOpenDialog.GetFolder` | last resort: the open directory when nothing is selected |

All paths are read with `IShellItem.GetDisplayName(SIGDN_FILESYSPATH)`. `GetSelection(true)` passes `fNoneImpliesFolder = TRUE`, so an empty selection returns the current folder.

### Button layout sync
A 50 ms WinForms `Timer` (started from `OnFolderChange` / `OnSelectionChange`) calls `AdjustButtons`:
- Hides the standard Open button (control ID 1) with `ShowWindow(SW_HIDE)`.
- Finds the custom Select button by caption (`FindChildByText`; strips `&` accelerators, case-insensitive match).
- Places it over the hidden Open button's rect, widened by 80 px, via `SetWindowPos(SWP_NOZORDER | SWP_NOACTIVATE)` — only moved when geometry actually changed, so dialog resizes stay aligned.

## COM Interfaces & GUID Reference

| Declaration | GUID | Role |
|-------------|------|------|
| `IOleWindow` | `00000114-0000-0000-C000-000000000046` | dialog's raw HWND |
| `FileOpenDialogRCW` (CLSID_FileOpenDialog) | `DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7` | the dialog object itself |
| `IFileDialog` | `42f85136-db7e-439c-85f1-e4075d135fc8` | base vtable of the Vista+ dialog |
| `IFileOpenDialog` | `d57c7288-d4ad-4768-be02-9d969532d960` | GetResults / GetSelectedItems |
| `IFileDialogCustomize` | `e6fdd21a-163f-4975-9c8c-a69f1ba37034` | adds the custom Select button |
| `IFileDialogEvents` | `973510DB-7D7F-452B-8975-74A85828D354` | OK / folder change / selection change |
| `IFileDialogControlEvents` | `36116642-D713-4b97-9B83-7484A9D00433` | Select button click |
| `IShellItem` | `43826D1E-E718-42EE-BC55-A1E261C37BFE` | single item → filesystem path |
| `IShellItemArray` | `B63EA76D-1F85-456F-A19C-48159EFA858B` | collection of selected items |
| `IServiceProvider` | `6D5140C1-7436-11CE-8034-00AA006009FA` | QueryService to reach the folder view |
| `IFolderView` (= `SID_SFolderView`) | `CDE725B0-CCC9-4519-917E-325D72FAB4CE` | Explorer folder view |
| `IFolderView2` | `1AF3A467-214F-4298-908E-06B03E0B39F9` | adds `GetSelection` |

Constants: `SIGDN_FILESYSPATH = 0x80058000`; `FOS_NOVALIDATE = 0x100`, `FOS_ALLOWMULTISELECT = 0x200`, `FOS_FORCEFILESYSTEM = 0x40`; custom button ID `1001`; layout timer 50 ms; Select button extra width 80 px.

## Setup in Any C# WinForms Project

1. Copy **`FileFolderDialog.cs`** into your project folder (or in Visual Studio: Right-click Project -> **Add -> Existing Item...**).
2. Add **`using FDL;`** (the namespace used in this project) at the top of your Form's `.cs` file.
3. Ensure your project targets Windows Forms (`<UseWindowsForms>true</UseWindowsForms>` in `.csproj`). FDL itself targets `net10.0-windows` with `Nullable` enabled.

---

## Usage Examples

### 1. Multi-Select into a ListView (current MainFrm.cs)
```
csharp
private void btnsrc_Click(object sender, EventArgs e)
{
    var dialog = new FileFolderDialog
    {
        Title = "Select Files or Folders",
        SelectButtonLabel = "Select"
    };

    if (dialog.ShowDialog(this) == DialogResult.OK)
    {
        foreach (string path in dialog.SelectedPaths)
        {
            // Prevent adding duplicate paths if clicked multiple times
            bool alreadyExists = false;
            foreach (ListViewItem existingItem in lstvsrc.Items)
            {
                if (existingItem.Text.Equals(path, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyExists = true;
                    break;
                }
            }

            if (!alreadyExists)
            {
                lstvsrc.Items.Add(new ListViewItem(path));
            }
        }

        lblstat.Text = $"Total items selected: {lstvsrc.Items.Count}";
    }
    else
    {
        lblstat.Text = "Selection canceled.";
    }
}
```

### 2. Single Selection into a TextBox
```csharp
private void btnBrowse_Click(object sender, EventArgs e)
{
    var dialog = new FileFolderDialog
    {
        Title = "Choose File or Folder",
        SelectButtonLabel = "Select"
    };

    if (dialog.ShowDialog(this) == DialogResult.OK && dialog.SelectedPaths.Length > 0)
    {
        txtPath.Text = dialog.SelectedPaths[0];
    }
}
```

### 3. Distinguishing Files vs. Folders
```csharp
foreach (string path in dialog.SelectedPaths)
{
    if (System.IO.Directory.Exists(path))
    {
        // Handle folder path
    }
    else if (System.IO.File.Exists(path))
    {
        // Handle file path
    }
}
```

### 4. Right-Click Context Menu on the ListView (MainFrm.cs)
```csharp
// Builds the right-click menu for lstvsrc
private void SetupListContextMenu()
{
    lstvsrc.MultiSelect = true;
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Remove Selected", null, (s, e) => RemoveSelected()));
    menu.Items.Add(new ToolStripMenuItem("Clear All", null, (s, e) => ClearAll()));
    lstvsrc.ContextMenuStrip = menu;
}
```
`RemoveSelected` deletes selected rows (reverse-index loop), `ClearAll` empties the list; both refresh `lblstat`.

---

## API Reference (`FileFolderDialog`)

| Member | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `Title` | `string` | `"Select source directory"` | Sets the dialog window title bar text. |
| `SelectButtonLabel` | `string` | `"Select"` | Sets the caption on the custom confirmation button. |
| `SelectedPaths` | `string[]` | `Array.Empty<string>()` | Array of full file and/or folder paths chosen by the user. |
| `ShowDialog(IWin32Window? owner)` | `DialogResult` | — | Opens the modal dialog. Returns `DialogResult.OK` or `DialogResult.Cancel`. |

---

## Complete Source Code (`FileFolderDialog.cs`)

```
csharp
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
```
