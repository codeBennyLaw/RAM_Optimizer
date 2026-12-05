Imports System
Imports System.Runtime.InteropServices
Imports System.Security.Principal
Imports System.ComponentModel
Imports System.Diagnostics

Module Program
    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Function SetProcessWorkingSetSize(ByVal hProcess As IntPtr, ByVal dwMinimumWorkingSetSize As IntPtr, ByVal dwMaximumWorkingSetSize As IntPtr) As Boolean
    End Function

    <DllImport("kernel32.dll", CharSet:=CharSet.Auto, SetLastError:=True)>
    Private Function GlobalMemoryStatusEx(<[In](), Out()> ByRef lpBuffer As MEMORYSTATUSEX) As Boolean
    End Function

    <DllImport("user32.dll")>
    Private Function GetForegroundWindow() As IntPtr
    End Function

    <DllImport("user32.dll")>
    Private Function GetWindowThreadProcessId(ByVal hWnd As IntPtr, ByRef lpdwProcessId As UInteger) As UInteger
    End Function

    <StructLayout(LayoutKind.Sequential)>
    Private Structure MEMORYSTATUSEX
        Public dwLength As UInteger
        Public dwMemoryLoad As UInteger
        Public ullTotalPhys As ULong
        Public ullAvailPhys As ULong
        Public ullTotalPageFile As ULong
        Public ullAvailPageFile As ULong
        Public ullTotalVirtual As ULong
        Public ullAvailVirtual As ULong
        Public ullAvailExtendedVirtual As ULong
    End Structure

    Private Structure ProcessCandidate
        Public Id As Integer
        Public Name As String
        Public WorkingSet As Long
    End Structure

    Private Structure ProcessSample
        Public Instance As Process
        Public Name As String
        Public WorkingSet As Long
        Public InitialProcessorTime As TimeSpan
    End Structure

    Sub Main()
        Console.WriteLine("=== 内存优化工具 ===")

        If Not IsAdministrator() Then
            Console.WriteLine("错误：需要管理员权限才能运行！")
            Console.WriteLine("请右键程序 -> 以管理员身份运行")
            Console.WriteLine("按任意键退出...")
            Console.ReadKey()
            Return
        End If

        Try
            Dim before = GetMemoryInfo()
            Console.WriteLine("优化前内存状态：")
            Console.WriteLine($"  总物理内存：{FormatBytes(before.Total)}")
            Console.WriteLine($"  可用物理内存：{FormatBytes(before.Available)}")
            Console.WriteLine()

            Console.WriteLine("自动策略：跳过前台和 CPU 活跃进程，不结束进程，也不修改进程优先级。")
            Console.WriteLine("正在自动识别低活动后台进程...")
            Dim snapshot = GetCandidates()
            Console.WriteLine($"自动筛选出 {snapshot.Candidates.Count} 个候选进程，跳过 {snapshot.BusySkipped} 个 CPU 活跃进程。")
            Dim cleanup = OptimizeMemory(snapshot.Candidates)

            System.Threading.Thread.Sleep(1000)
            Dim after = GetMemoryInfo()
            Dim freed = after.Available - before.Available

            Console.WriteLine("操作后内存状态：")
            Console.WriteLine($"  总物理内存：{FormatBytes(after.Total)}")
            Console.WriteLine($"  可用物理内存：{FormatBytes(after.Available)}")
            Console.WriteLine()

            Console.WriteLine("===== 优化结果 =====")
            Console.WriteLine($"  可用内存变化：{FormatBytes(freed)}")
            Console.WriteLine($"  可用内存变化占比：{If(before.Total > 0, (freed / before.Total) * 100, 0):F2}%")
            Console.WriteLine($"  清理调用：成功 {cleanup.Succeeded}，失败 {cleanup.Failed}，尝试 {cleanup.Attempted}，因进程状态变化跳过 {cleanup.Skipped}")
            Console.WriteLine()

        Catch ex As Exception
            Console.WriteLine($"优化过程中发生错误：{ex.Message}")
            Console.WriteLine($"详细信息：{ex}")
        End Try

        Console.WriteLine("按任意键退出...")
        Console.ReadKey()
    End Sub

    Private Function IsAdministrator() As Boolean
        Using identity = WindowsIdentity.GetCurrent()
            Return New WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)
        End Using
    End Function

    Private Function GetCandidates() As (Candidates As List(Of ProcessCandidate), BusySkipped As Integer)
        Dim candidates As New List(Of ProcessCandidate)()
        Dim samples As New List(Of ProcessSample)()
        Dim currentId As Integer
        Dim currentSessionId As Integer

        Using current = Process.GetCurrentProcess()
            currentId = current.Id
            currentSessionId = current.SessionId
        End Using

        Dim foregroundId = GetForegroundProcessId()
        Const minimumWorkingSetBytes As Long = 128L * 1024 * 1024
        Const maximumCpuPercent As Double = 5.0
        Dim timer = Stopwatch.StartNew()

        For Each proc In Process.GetProcesses()
            Dim keepProcess = False
            Try
                If proc.Id = 0 OrElse proc.Id = 4 OrElse proc.Id = currentId OrElse proc.Id = foregroundId OrElse proc.SessionId <> currentSessionId Then
                    Continue For
                End If

                Dim workingSet = proc.WorkingSet64
                If workingSet >= minimumWorkingSetBytes Then
                    samples.Add(New ProcessSample With {
                        .Instance = proc,
                        .Name = proc.ProcessName,
                        .WorkingSet = workingSet,
                        .InitialProcessorTime = proc.TotalProcessorTime
                    })
                    keepProcess = True
                End If
            Catch
                Continue For
            Finally
                If Not keepProcess Then
                    proc.Dispose()
                End If
            End Try
        Next

        System.Threading.Thread.Sleep(500)
        timer.Stop()
        Dim busySkipped = 0

        For Each sample In samples
            Try
                Dim cpuTime = sample.Instance.TotalProcessorTime - sample.InitialProcessorTime
                Dim cpuPercent = Math.Max(0, cpuTime.TotalMilliseconds) / timer.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100

                If cpuPercent <= maximumCpuPercent Then
                    candidates.Add(New ProcessCandidate With {
                        .Id = sample.Instance.Id,
                        .Name = sample.Name,
                        .WorkingSet = sample.WorkingSet
                    })
                Else
                    busySkipped += 1
                End If
            Catch
                Continue For
            Finally
                sample.Instance.Dispose()
            End Try
        Next

        candidates.Sort(Function(left, right) right.WorkingSet.CompareTo(left.WorkingSet))
        If candidates.Count > 50 Then
            candidates.RemoveRange(50, candidates.Count - 50)
        End If

        Return (candidates, busySkipped)
    End Function

    Private Function GetForegroundProcessId() As Integer
        Dim foregroundWindow = GetForegroundWindow()
        If foregroundWindow = IntPtr.Zero Then
            Return -1
        End If

        Dim processId As UInteger
        GetWindowThreadProcessId(foregroundWindow, processId)
        Return CInt(processId)
    End Function

    Private Function OptimizeMemory(candidates As List(Of ProcessCandidate)) As (Attempted As Integer, Succeeded As Integer, Failed As Integer, Skipped As Integer)
        Dim attempted = 0
        Dim succeeded = 0
        Dim failed = 0
        Dim skipped = 0
        Dim currentId As Integer
        Dim currentSessionId As Integer

        Using current = Process.GetCurrentProcess()
            currentId = current.Id
            currentSessionId = current.SessionId
        End Using

        For Each candidate In candidates
            Try
                Using proc = Process.GetProcessById(candidate.Id)
                    If proc.Id = currentId OrElse proc.SessionId <> currentSessionId OrElse proc.Id = GetForegroundProcessId() OrElse Not String.Equals(proc.ProcessName, candidate.Name, StringComparison.OrdinalIgnoreCase) Then
                        skipped += 1
                        Continue For
                    End If

                    attempted += 1
                    If SetProcessWorkingSetSize(proc.Handle, New IntPtr(-1), New IntPtr(-1)) Then
                        succeeded += 1
                    Else
                        failed += 1
                    End If
                End Using
            Catch
                attempted += 1
                failed += 1
            End Try
        Next

        Return (attempted, succeeded, failed, skipped)
    End Function

    Private Function GetMemoryInfo() As (Total As Long, Available As Long)
        Dim memInfo As New MEMORYSTATUSEX() With {.dwLength = CUInt(Marshal.SizeOf(GetType(MEMORYSTATUSEX)))}
        If Not GlobalMemoryStatusEx(memInfo) Then
            Throw New Win32Exception(Marshal.GetLastWin32Error())
        End If

        Return (CLng(memInfo.ullTotalPhys), CLng(memInfo.ullAvailPhys))
    End Function

    Private Function FormatBytes(bytes As Long) As String
        Dim units = {"B", "KB", "MB", "GB", "TB"}
        Dim size = CDbl(Math.Abs(bytes))
        Dim unitIndex = 0

        While size >= 1024 AndAlso unitIndex < units.Length - 1
            size /= 1024
            unitIndex += 1
        End While

        Dim sign = If(bytes < 0, "-", "")
        Return $"{sign}{size:F2} {units(unitIndex)}"
    End Function
End Module
