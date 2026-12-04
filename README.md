# 桌面翻译

一个约 31 KB 的 Windows 中英翻译工具，适合查单词和翻短句。双击即可打开，通过百度通用文本翻译 API 联网翻译。

## 开始使用

1. 在 [Releases](../../releases/latest) 下载 `DesktopTranslator.exe`，双击打开。
2. 在[百度翻译开放平台](https://fanyi-api.baidu.com/access/0)开通「通用文本翻译」，从管理控制台取得 APP ID 和密钥。
3. 在程序里点「百度设置」，填入这两项，再点「验证并保存」。程序会向百度发送一句示例做验证，并用 Windows 加密保存凭据。

在原文框输入文字后，按 **Enter** 翻译，按 **Shift+Enter** 换行。默认自动选择中英翻译方向，也可以用下拉菜单指定目标语言。每次可翻译最多 750 个字符，译文可通过「复制译文」按钮复制。

翻译时，原文会直接发送给百度接口。服务额度和计费以百度开放平台显示为准。

## 从源码构建

在装有 .NET Framework 4.8 的 Windows 电脑上，用 PowerShell 在仓库根目录运行：

```powershell
.\build.ps1
```

构建结果位于 `dist\DesktopTranslator.exe`。脚本使用随 .NET Framework 提供的 C# 编译器，程序界面由 Windows Forms 实现。
