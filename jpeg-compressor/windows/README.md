# Windows desktop package

The Windows download uses a Windows Forms interface with drag-and-drop, JPEG preview and Save As. It calls the original C++ encoder from a private temporary directory. The installer targets x64 Windows 10 and 11, installs for the current user and adds a Start menu shortcut.

The desktop app takes uncompressed, bottom-up, 24-bit BMP files with a 40-byte information header and a pixel array starting at offset 54. The packaged encoder uses the project's fixed quantization tables.

## Build

Use an x64 Visual Studio Developer PowerShell, the Windows .NET Framework compiler and the WiX Toolset 3.14.1 portable binaries. Check out [the encoder repository](https://github.com/BowenXu0608/Homework9-JPEG-compress) at commit `ff5fe7ee27fefbc1cf9f052f25bffad61273a7df`.

```powershell
.\Build.ps1 -EncoderSource C:\src\Homework9-JPEG-compress -WixRoot C:\tools\wix3141 -OutputDirectory C:\build\jpeg
```

You can also pass `-MingwCompiler` with the path to MinGW GCC's `g++.exe` to build the encoder with static compiler runtime libraries.

The build produces `BMP-to-JPEG-Compressor-Setup-1.0.0-x64.msi`. The installer includes the encoder's MIT license.
