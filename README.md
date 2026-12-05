# RAM Optimizer (VB.NET)

一个基于 VB.NET 的 Windows 内存优化命令行工具。

## 功能

- 检查管理员权限
- 读取系统总内存与可用内存
- 自动筛选当前登录会话中非前台、工作集至少 128 MB、采样 CPU 占用不高于 5% 的后台进程
- 最多自动处理 50 个候选进程，并在调用前再次检查进程身份和前台状态
- 通过 `SetProcessWorkingSetSize` 尝试回收候选进程的工作集
- 输出可用内存变化以及成功/失败的调用数量

程序不会结束进程，也不会修改进程优先级。CPU 时间不是可回收的内存资源；要降低 CPU 占用，必须减少或限制正在运行的工作负载。程序只跳过采样期间 CPU 活跃的进程，避免对其工作集进行自动修剪。

> 工作集修剪不等于永久释放物理内存。Windows 可能在需要时重新将页面调回工作集，因此结果会随系统负载变化；后台应用被修剪后恢复使用时也可能短暂卡顿。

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