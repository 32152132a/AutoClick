# AutoClick 1.1.2

Windows 10/11 x64 定时桌面操作工具，C# / WPF / .NET 10。

## 使用
安装 AutoClick-Setup.exe 或解压便携包后运行 AutoClick.exe，无需安装 .NET。
界面默认显示为屏幕右下角的小面板，拖动标题区域可移动。点任务下拉框旁的 ＋ 创建任务；点「设置节点」并拖动框选位置，使用时钟旁的日历图标设置日期，再填写秒级时间和操作类型，再启动任务。重命名、启用/禁用、删除任务、执行记录、截图目录和退出在 ⋯ 菜单中。
同一时间按创建顺序串行操作。输入文字不追加发送键；多行中的换行会作为 Enter 输入，请确认目标软件对换行的处理。
测试位置只移动鼠标并显示红圈。Esc 取消框选。
启动任务后面板收起，避免遮挡点击目标。双击托盘图标可打开面板。小虫会在到点前约 1.5 秒出发，操作成功后返回。系统关闭动画效果时，定时任务会照常执行。打开「⋯ → 试玩小虫动画」可观看来回动画，此预览不会操作鼠标。
关闭窗口进入托盘；托盘菜单退出才会结束程序。Ctrl+Alt+F12 紧急停止所有任务。
任务运行中需先停止再编辑。启动时过期节点标记错过；重启不会自动启动任务。休眠时停止所有任务，恢复后需手动启动。
执行期间请保持电脑解锁、目标窗口可见，不要同时操作鼠标键盘；管理员程序可能拒绝普通权限输入。

配置：%LOCALAPPDATA%\AutoClick\Config\tasks.json，原子保存并保留 .bak；损坏时提供恢复选择，不静默覆盖。
日志：%LOCALAPPDATA%\AutoClick\Logs；不记录输入内容。配置文件包含用户输入文本，请勿配置密码。
截图：默认 %LOCALAPPDATA%\AutoClick\Screenshots，可在界面修改。截图结果与操作结果独立，截图成功不保证目标软件收到输入。
卸载保留用户配置、截图和历史记录。

## 构建
安装 .NET 10 SDK 和 Inno Setup 6（或将工具放到 tools/dotnet、tools/inno），运行 powershell -ExecutionPolicy Bypass -File build.ps1。
输出 dist/AutoClick/AutoClick.exe、dist/AutoClick-Setup.exe、dist/AutoClick-Portable.zip。
发布程序限定从应用目录加载随包附带的 Windows x64 私有 .NET 10 运行时，不依赖全局 .NET 安装。请保留 EXE 旁的 hostfxr.dll、host 和 shared 目录，不要单独复制 EXE。

## 验收
需在交互式 Windows 桌面验证左右点击、中文/多行输入、紧急停止、休眠、托盘及截图。
需在 100%、125%、150% 和多显示器负坐标、不同缩放组合验证框选和点击一致性。
代码启用 PerMonitorV2，使用虚拟桌面绝对坐标。








