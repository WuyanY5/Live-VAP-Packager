# Live-VAP-Packager
Windows VAP Resource Packaging Tool
# Live VAP Packager

Windows VAP Resource Packaging Tool

## 项目介绍

Live VAP Packager 是一款 Windows 桌面资源打包工具，主要用于直播礼物、座驾及视觉素材的批量整理和导出。

## 当前版本

**V2.2**

程序版本：2.2.5.0

## 核心功能

- 多组素材批量导入
- 主素材、JSON、图标自动配对
- 支持 MP4、WebP、SVGA、PNG
- 自动拼音转换
- PNG 图标统一转换
- 自动生成独立资源文件夹
- 自动生成 ZIP 压缩包
- 北京时间戳管理
- 重复导出保护
- VAP 转换工具
- Honeycam 路径记忆

## 开发环境

- Windows
- C#
- Windows Forms
- .NET Framework 4.5+

## 编译方法

进入源码目录，在 PowerShell 执行：

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1

编译完成后，程序生成在 bin 目录。

## 第三方依赖

拼音字库及相关第三方组件遵循各自许可证。

Honeycam 需要单独安装。

## 版本记录

### V2.2
- 优化资源打包流程
- 优化文件命名
- 优化拼音转换
- 增加 Honeycam 路径记忆
- 保留原有核心功能
