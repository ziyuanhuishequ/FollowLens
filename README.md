# 随鼠聚焦 · FollowLens

讲解表格、录制教程或看小字时，按一下 **Ctrl + Q**，聚焦圈就会跟着指针移动。快捷键开关效果时设置主界面保持打开，不会自动隐藏。设置中也可开启“按住快捷键显示”，按住 **Ctrl + Q** 时显示，松开即关闭。

**Windows 10 / 11 x64**　·　**单文件版**　·　**免安装**　·　[GPL v3](LICENSE)

[查看在线介绍页](https://ziyuanhuishequ.github.io/FollowLens/)　·　[查看 1.6 更新说明与校验值](docs/release-1.6.md)　·　[查看图文演示](docs/index.html)

## 试一试

从 **Releases → v1.6.0 → Assets** 选择 `FollowLens.exe`。双击后点「保存并开启」，移动鼠标，再按 **Esc** 关闭效果。Ctrl + Q 开关效果时，设置窗口保持显示。

<img src="docs/images/follow.webp" alt="冰蓝光圈从温度移到湖面帆船，再回到太阳" width="420">

*示例画面用软件的渲染器生成，使用冰蓝荧光和 1.75 倍放大。*

## 选一种适合当前内容的模式

![同一张天气卡片在聚焦、放大和组合模式下的对比](docs/images/modes.png)

- **聚焦遮罩**　讲解图表时压暗外围，圈内保持原始大小。
- **局部放大**　阅读小字时放大指针附近的内容，周围保留原画面。
- **聚焦并放大**　同时突出细节和所在位置。默认直径 360 px，放大 1.35 倍。

| 操作 | 默认按键 |
| --- | --- |
| 开启或关闭效果 | Ctrl + Q |
| 关闭效果 | Esc |
| 调整区域大小 | Ctrl + 滚轮 |
| 调整倍率 | Ctrl + Shift + 滚轮 |

两个滚轮组合仅在效果开启时生效。勾选「按住快捷键显示」后，按住完整组合键时效果跟随指针显示，松开任一组合键成员后自动隐藏。若快捷键被占用，单击「键盘开关」后按新组合键并保存。

## 调整轮廓和光晕

<img src="docs/images/settings.png" width="48%" alt="随鼠聚焦设置窗口"> <img src="docs/images/rim.png" width="48%" alt="边框和光晕调色窗口">

区域可选圆形、椭圆、圆角矩形或矩形，倍率可调至 5 倍。打开「边框与光效」，从六种预设起步，或分别输入边框与光晕的十六进制颜色。想要柔和的轮廓，可将边框粗细设为 0，只留光晕。需要高对比度时，可增加荧光亮度或外围暗度。

局部放大使用 Windows 原生缩放组件，录屏中也会显示，跟随更轻快。缩放锐度由 Windows 系统处理。远程桌面和受保护的内容可能限制放大。

## 开机启动与设置

「开机启动」默认关闭。先把 EXE 放到固定位置，勾选后保存。下次登录当前 Windows 账户时，程序以 `--tray` 参数进入托盘，等待快捷键唤起。取消勾选并保存即可关闭。移动或重命名文件前请先关闭此选项，移好后重新启用。启动项保存在当前用户的 Windows Run 项下，名称为 `FollowLens`。

设置存放于 `%LOCALAPPDATA%\FollowLens\FollowLens.ini`。尚无用户设置时，软件会读取 EXE 同目录的旧版 `FollowLens.ini`，保存时保留旧文件。升级前请先从托盘退出旧版。

## 从源码构建

在 64 位 Windows 上使用 Windows PowerShell 5.1 和 .NET Framework 4.8，运行以下命令。无需安装第三方库。

```powershell
.\build.ps1
.\dist\FollowLens.exe --self-test | Out-Host
$LASTEXITCODE
```

自检通过时退出码为 0。屏幕采样和绘制在本机完成。程序无需联网。

Copyright © 2026 FollowLens contributors. 本项目按 [GNU GPL 第 3 版](LICENSE)（GPL-3.0-only）授权，不提供担保。托盘菜单中也可查看完整许可。
