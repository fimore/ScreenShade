# 屏幕遮罩（ScreenShade）

一个仅面向 Windows x64 的轻量托盘工具。它在每台显示器上覆盖可调透明度的黑色遮罩，让已经处于最低硬件亮度的屏幕看起来更暗。

## 功能

- 单击系统托盘图标，弹出遮罩强度滑块（0%–90%）
- 首次启动会自动显示一次控制面板，方便确认程序位置与当前强度
- 多显示器全屏覆盖，连接或断开显示器后自动适配
- 遮罩始终置顶，但不会抢焦点、拦截鼠标或出现在 Alt+Tab 中
- 可随时暂停遮罩或从托盘菜单退出
- 自动保存遮罩强度和启用状态
- 可选“随 Windows 启动”，无需管理员权限
- 限制为 Windows x64，支持发布为单文件程序

> 注意：屏幕遮罩只会降低画面发出的可见亮度，不会降低显示器背光功耗，也不会替代显示器自身的亮度调节。

## 开发运行

需要 Windows x64 和 .NET 10 SDK：

```powershell
dotnet run -c Release
```

程序启动后不会显示主窗口，请在系统托盘（可能位于“隐藏的图标”中）查找圆形半明半暗图标。

## 发布单文件版本

```powershell
dotnet publish -c Release -r win-x64 -o dist
```

发布结果位于 `dist\ScreenShade.exe`，可以直接运行，不要求目标电脑预装 .NET。

如需重新生成应用图标：

```powershell
powershell -ExecutionPolicy Bypass -File tools\Generate-AppIcon.ps1
```

设置保存在 `%LOCALAPPDATA%\ScreenShade\settings.json`。
