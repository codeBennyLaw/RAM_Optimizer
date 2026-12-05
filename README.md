# RAM Optimizer (VB.NET)

一个基于 VB.NET 的 Windows 内存优化命令行工具。

## 功能

- 检查管理员权限
- 读取系统总内存与可用内存
- 按工作集占用列出当前登录会话中较大的进程
- 用户选择后，通过 `SetProcessWorkingSetSize` 尝试回收所选进程的工作集
- 输出可用内存变化以及成功/失败的调用数量

程序不会结束进程。输入列表序号（如 `1,3`）选择目标，输入 `A` 选择显示的全部进程，直接回车则取消。

> 工作集修剪不等于永久释放物理内存。Windows 可能在需要时重新将页面调回工作集，因此结果会随系统负载变化；对正在使用的应用进行修剪也可能造成短暂卡顿。请只选择你了解的进程。

## 运行前提

- 操作系统：Windows
- SDK：.NET 8 SDK（开发/编译时）
- 运行权限：建议“以管理员身份运行”

> 说明：本项目调用 `kernel32.dll`，因此不是跨 Linux/macOS 的通用程序。

## 本地编译

```powershell
dotnet restore
dotnet build -c Release
```

产物默认在：

- `bin/Release/net8.0-windows/`

## 发布为可分发 EXE

### 方法 1：单架构手动发布

```powershell
# x64
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false

# x86
dotnet publish -c Release -r win-x86 --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false

# ARM64
dotnet publish -c Release -r win-arm64 --self-contained true /p:PublishSingleFile=true /p:PublishTrimmed=false
```

### 方法 2：一键发布三种 Windows 架构

```powershell
./publish.ps1
```

输出目录：

- `publish/win-x64/`
- `publish/win-x86/`
- `publish/win-arm64/`