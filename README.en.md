# Duplicate File Finder (Kopya Dosya Bulucu)

[Türkçe](README.md) | **English**

A small Windows app that finds files with exactly the same content (duplicates) and lets you safely remove the ones wasting space. It finds them even when the file names are different.

**[Download KopyaBulucu.exe](https://github.com/uslumehmet/KopyaDosyaBulucu/releases/latest/download/KopyaBulucu.exe)** · Windows 10 / 11 · No installation needed

![Screenshot](docs/screenshot-en.png)

## What can it do?

- Scans one or more folders (including subfolders); you can drag and drop folders onto the window
- Groups files with identical content even if their names differ; the group wasting the most space comes first
- Automatically picks which copy to keep in each group: the oldest (the original), the newest or the one with the shortest folder path
- Shows **Keep** or **Delete** next to every file, so you can see at a glance what will be removed
- Never deletes permanently: marked files go to the **Recycle Bin**
- Right before deleting, compares each file **byte by byte** with the copy that stays in its group; files that changed after the scan are left alone
- Won't let you delete every copy in a group
- Skips program, project and virtual machine files (`node_modules`, `.git`, `bin`, `obj`, `.vmdk` virtual disks, etc.). They do contain identical files, but deleting them breaks that program or virtual machine
- Can skip hidden/system files and very small files
- Stays smooth with tens of thousands of results
- Turkish and English interface

## How does it work?

Files are compared in three steps. Each step only looks at the files that passed the previous one, so nothing is read from disk unnecessarily:

1. **Size:** two files with different sizes cannot be duplicates.
2. **First 64 KB:** only the beginning of same-size files is read; most different files are ruled out here.
3. **SHA-256:** the remaining files are fingerprinted in full. Matching fingerprints mean identical content.
4. **Before deleting:** each marked file is compared byte by byte once more with the copy that stays in its group. If even one byte differs, it is not deleted.

Two different files having the same SHA-256 fingerprint by chance is practically impossible; step 4 also protects against files that change between the scan and the deletion.

## Usage

Download the exe and double-click it. Choose folders with **Add folder...** and click **Scan**.

The sentence at the bottom decides which file stays: **Keep [the oldest file] in each group, [Mark the rest]**. Clicking the button leaves your chosen file in each group as **Keep** (green) and marks the others as **Delete** (red). You can change marks one by one by clicking the box or pressing Space. Review the list and click **Move marked files to Recycle Bin**. Double-click a file to show it in File Explorer.

On first launch Windows may show a "Windows protected your PC" message. The app is not code-signed, so you can get past it with **More info → Run anyway**.

## Development

Written in C# with .NET 10 (WinForms). Building the code requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). It is not needed to use the app.

```
dotnet run --project src/KopyaBulucu
dotnet test
```

- `src/KopyaBulucu`: the window
- `src/KopyaBulucu.Core`: scanning, comparison and selection rules
- `tests`: unit tests

## License

[MIT](LICENSE)
