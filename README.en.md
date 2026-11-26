# Duplicate File Finder (Kopya Dosya Bulucu)

[Türkçe](README.md) | **English**

A small Windows app that finds files with exactly the same content (duplicates) and lets you safely remove the ones wasting space. It finds them even when the file names are different.

**[Download KopyaBulucu.exe](https://github.com/uslumehmet/KopyaBulucu/releases/latest/download/KopyaBulucu.exe)** · Windows 10 / 11 · No installation needed

![Screenshot](docs/screenshot-en.png)

## What can it do?

- Scans one or more folders (including subfolders); you can drag and drop folders onto the window
- Groups files with identical content even if their names differ; the group wasting the most space comes first
- Automatically picks which copy to keep in each group: the oldest (the original), the newest or the one with the shortest folder path
- Never deletes permanently: selected files go to the **Recycle Bin**
- Won't let you delete every copy in a group
- Can skip hidden/system files and very small files
- Turkish and English interface

## How does it work?

Files are compared in three steps. Each step only looks at the files that passed the previous one, so nothing is read from disk unnecessarily:

1. **Size:** two files with different sizes cannot be duplicates.
2. **First 64 KB:** only the beginning of same-size files is read; most different files are ruled out here.
3. **SHA-256:** the remaining files are fingerprinted in full. Matching fingerprints mean identical content.

## Usage

Download the exe and double-click it. Choose folders with **Add folder...** and click **Scan**. In the results, **Select the others** keeps one file per group and ticks the rest; review the list and click **Move selected to Recycle Bin**. Double-click a file to show it in File Explorer.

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
