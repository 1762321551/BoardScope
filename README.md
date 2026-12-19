# BoardScope

**Windows 桌面端的 PCB 网络查看和电源分析工具** · 中文界面 · C# / C++ · x64

[下载 Windows 版](https://github.com/1762321551/BoardScope/releases/download/v0.9.2/BoardScope-0.9.2-Windows-x64.zip)　·　[版本与校验值](https://github.com/1762321551/BoardScope/releases/tag/v0.9.2)　·　[使用说明](使用说明.md)

用网名、位号或引脚定位走线，在板图上查看同一网络分布在哪些层，再按设定的负载估算供电和回流路径的压降、损耗。

## 商业使用与二次开发

- **商业使用**　如需将 BoardScope 用于商业用途，请先通过 [1762321551@qq.com](mailto:1762321551@qq.com) 联系作者。
- **二次开发**　如进行二次开发，请在项目说明中 @ 原作者 [@1762321551](https://github.com/1762321551)，并注明 [BoardScope 项目来源](https://github.com/1762321551/BoardScope)。

## 第一次使用

1. 在 Windows x64 上安装 [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)，完整解压 Windows 版，运行 `BoardScope.exe`。程序未做数字签名。
2. 启动后可直接操作由代码生成的教学图。把鼠标移到走线上查看名称，单击高亮，按 **Ctrl+F** 查找网络，按 **F3** 跨层，按 **Esc** 清除。
3. 点击 **运行直流分析**，切换压降、电流与损耗视图。改变负载后重新计算，观察结果的变化。

## 能做什么

| 功能 | 使用范围 |
| --- | --- |
| 导入与查看 | 支持部分 Altium Designer、OrCAD、Allegro、KiCad 格式，以及 Gerber、钻孔、BOM 和网表。可识别的信息随文件版本、属性和本机转换工具而变。 |
| 网络追踪 | 走线和焊盘悬停提示、网名标注、同名高亮、引脚定位与切层。没有可靠属性或存在冲突时留空。 |
| 电源分析 | 铜箔直流电阻、回流、多负载、过孔、压降和功耗估算，支持热图与报告。 |
| 工作条件 | 本地读取 PDF，核对器件的供电范围。可选用自备 API Key 辅助提取指定页面。 |
| 瞬态 | 安装兼容的 ngspice 共享库后，可检查集总参数下的负载阶跃响应。 |

同名高亮不能证明物理连通。仅有布局预览时不能计算铜阻。数值依赖端点、铜厚、网格、叠层和模型假设，使用前请结合原始资料与测量核实。本工具未覆盖完整芯片行为、电磁场或热耦合仿真。

## 数据处理

默认可离线使用。AI 功能需要用户配置服务并确认发送，服务将收到指定手册页的文字、可选页图、目标器件与引脚等信息。请先核对发送范围和服务地址。公开分发仅含软件与通用说明，教学图由程序在内存中生成。

## 从源码构建

在 Windows x64 上安装 .NET 9 SDK，使用 PowerShell 7 从仓库根目录运行以下命令。

```powershell
.\build.ps1 -Test
.\publish\BoardScope.exe
```

常规构建会验证 C++ 源码与预编译求解器的哈希，再运行离线测试并生成桌面程序。只编译时可省略 `-Test`。若修改原生求解器，安装 Python 3.10+ 和 MSYS2 UCRT64 GCC 工具链后执行 `.\build.ps1 -RebuildNative -Test`。重新编译产生的 DLL 若与随附清单不同，后续构建仍需指定 `-RebuildNative`。可选执行 `node test/network.cjs` 或用装有 NumPy 的 Python 运行 `python test/native.py`。

| 目录 | 内容 |
| --- | --- |
| `app/` | Windows 桌面程序、导入器、报告、手册和计算逻辑 |
| `app/wwwroot/` | 可选的 WebView2 界面 |
| `native/` | C++ 铜箔求解器源码与校验清单 |
| `bin/` | 离线构建依赖和 Windows x64 原生库 |
| `test/` | 数值与电路测试脚本 |

第三方组件见 [依赖说明](THIRD-PARTY.md) 与 [许可原文](THIRD-PARTY-NOTICES.txt)。本仓库未为 BoardScope 自有代码指定开源许可证。
