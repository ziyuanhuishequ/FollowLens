# 随鼠聚焦 1.4 · 单文件版

**Windows 10 / 11 x64**　·　**FollowLens.exe**　·　**97,792 字节**　·　**GPL v3**

在 GitHub Release 的 **Assets** 中选择 `FollowLens.exe`，双击即可使用。需要 Windows 的 .NET Framework 4.8。源代码归档供开发者使用。

![聚焦、局部放大和组合模式对比](images/modes.png)

## 这次更新

- **开机启动**　勾选并保存后，下次登录 Windows 自动进入托盘。默认关闭，仅对当前用户生效。
- **单文件分发**　图标和 GPL 第 3 版全文均已内嵌。设置改存到 `%LOCALAPPDATA%\FollowLens`，移动 EXE 时同一账户仍可使用原设置。
- **旧版迁移**　从托盘退出旧版。在没有新版设置时，把新版放在旧 `FollowLens.ini` 旁运行一次并保存即可导入，旧文件保持原样。

## 跟随演示

![使用冰蓝荧光追踪模拟天气卡片上的细节](images/follow.webp)

按 **Ctrl + Q** 或 **鼠标后退侧键** 开关，按 **Esc** 收起。按住 **Ctrl** 滚动调大小，再加 **Shift** 调倍率。需要更换颜色，进入「边框与光效」即可预览。

普通模式下部分录屏工具可能看不到效果。可切换到录屏兼容模式，兼容模式下不提供锐化。

## 文件校验

在下载目录运行 `Get-FileHash .\FollowLens.exe -Algorithm SHA256`，与该版本的散列值核对。

```text
9F69B89AEE43C809B954F22307214CD919B753B8512155B776661F834282451B
```

[软件介绍与构建方法](../README.md)　·　[GNU GPL 第 3 版](../LICENSE)
