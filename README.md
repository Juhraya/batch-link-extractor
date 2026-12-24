# 批量链接提取

Windows 桌面工具。选择或拖入压缩文件，从 TXT 文件中提取有效的 ed2k 文件链接，并批量整理结果。

## 功能

- 支持 7z、RAR、ZIP、TAR、CAB、ARJ、LZH/LHA，以及 7z/ZIP `.001` 首卷。
- 读取压缩文件内各级目录中的 TXT，无需解出其他文件。
- 识别 UTF-8、UTF-16、UTF-32、GB18030/GBK 和 Big5 编码。
- 按需输入压缩包密码，支持链接去重、取消操作和复制结果。
- 提供失败原因、读取上限和处理超时提示。

## 运行

使用 Windows 10/11 和 .NET Framework 4.8。请将 `7z.exe` 和其配套的 `7z.dll` 放入程序同目录的 `tools/7zip/` 文件夹，然后运行 `批量链接提取.exe`。

## 编译

在装有 .NET Framework 4.8 开发工具的 Windows 命令行中运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译结果写入 `bin/批量链接提取.exe`。
