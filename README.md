# FDL — File & Folder Dialog

[![NuGet](https://img.shields.io/badge/NuGet-FDL%201.0.0-004880?logo=nuget)](https://www.nuget.org/packages/FDL)

A standalone, zero-dependency C# WinForms component that shows **both files and folders** in one standard Windows file picker, with a custom **Select** button replacing the default **Open** button. Includes a small demo app that collects selected paths into a list.

![FDL demo app](https://raw.githubusercontent.com/geno-ymsg/FDL/main/docs/FDL.JPG)

![FDL dialog — files and folders in one picker](https://raw.githubusercontent.com/geno-ymsg/FDL/main/docs/FDL1.JPG)

![FDL — mixed file+folder selection returned to the demo](https://raw.githubusercontent.com/geno-ymsg/FDL/main/docs/FDL2.JPG)

Targets **.NET 10** (`net10.0-windows`) on Windows. No NuGet packages, no external dependencies — just the Windows COM `IFileOpenDialog` API via P/Invoke and COM interop.

## Install

```
dotnet add package FDL
```

Or search for `FDL` in Visual Studio's NuGet Package Manager.

I couldn't find anything recent that could do this. I know a lot of people would love to have this function, so they don't have to make two separate dialog boxes, one for files and one for folders.
This is somewhat easy in c++, but finding something recently made that was close to this was hard to find. 

## What it does

- Select **single folders, multiple folders, files, or any Ctrl-clicked mix** of files and folders — the standard `OpenFileDialog` can't do mixed file+folder multi-select; this can, via `IFolderView2.GetSelection`.
- Clicking **Select** on a highlighted folder returns its path instead of navigating into it. Double-clicking a folder still navigates inside normally.
- If nothing is highlighted when **Select** is clicked, it returns the currently open directory.
- Hides the standard **Open** button and keeps the custom **Select** button aligned and widened even when the dialog is resized.

## Project layout

| File | Purpose |
|------|---------|
| `FileFolderDialog.cs` | The reusable dialog component — copy this into any WinForms project |
| `MainFrm.cs` | Demo app: picks files/folders into a ListView, with right-click Remove/Clear |
| `FileFolderReference.md` | Full technical reference: COM interfaces, GUIDs, capture strategies, usage examples |

## Build & run

```
dotnet build
dotnet run
```

Or open `FDL.slnx` in Visual Studio and press F5.

## Usage

Copy `FileFolderDialog.cs` into your WinForms project (`<UseWindowsForms>true</UseWindowsForms>`), then:

```csharp
using FDL;

var dialog = new FileFolderDialog
{
    Title = "Select Files or Folders",
    SelectButtonLabel = "Select"
};

if (dialog.ShowDialog(this) == DialogResult.OK)
{
    foreach (string path in dialog.SelectedPaths)
        Console.WriteLine(path);
}
```

| Member | Description |
|--------|-------------|
| `Title` | Dialog window title bar text |
| `SelectButtonLabel` | Caption on the custom confirmation button |
| `SelectedPaths` | `string[]` of the chosen file/folder paths after OK |
| `ShowDialog(owner)` | Shows the dialog modally; returns `OK` or `Cancel` |

See [FileFolderReference.md](FileFolderReference.md) for how the selection capture chain works (three fallback strategies) and the complete COM interface/GUID reference.
## License

[MIT](LICENSE) © 2026 geno-ymsg
