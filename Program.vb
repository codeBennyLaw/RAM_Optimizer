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

            Dim candidates = GetCandidates()
            Dim selectedIds = SelectCandidates(candidates)
            Dim cleanup As (Attempted As Integer, Succeeded As Integer, Failed As Integer) = (0, 0, 0)

            If selectedIds.Count > 0 Then
                Console.WriteLine()
                Console.WriteLine("正在尝试回收所选进程的工作集...")
                cleanup = OptimizeMemory(selectedIds)
            Else
                Console.WriteLine("未选择进程，已取消清理。")
            End If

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
            Console.WriteLine($"  清理调用：成功 {cleanup.Succeeded}，失败 {cleanup.Failed}，尝试 {cleanup.Attempted}")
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

    Private Function GetCandidates() As List(Of ProcessCandidate)
        Dim candidates As New List(Of ProcessCandidate)()
        Dim currentId = Process.GetCurrentProcess().Id
        Dim currentSessionId = Process.GetCurrentProcess().SessionId

        For Each proc In Process.GetProcesses()
            Try
                If proc.Id = 0 OrElse proc.Id = 4 OrElse proc.Id = currentId OrElse proc.SessionId <> currentSessionId Then
                    Continue For
                End If

                Dim workingSet = proc.WorkingSet64
                If workingSet > 0 Then
                    candidates.Add(New ProcessCandidate With {
                        .Id = proc.Id,
                        .Name = proc.ProcessName,
                        .WorkingSet = workingSet
                    })
                End If
            Catch
                Continue For
            Finally
                proc.Dispose()
            End Try
        Next

        candidates.Sort(Function(left, right) right.WorkingSet.CompareTo(left.WorkingSet))
        If candidates.Count > 20 Then
            candidates.RemoveRange(20, candidates.Count - 20)
        End If

        Return candidates
    End Function

    Private Function SelectCandidates(candidates As List(Of ProcessCandidate)) As List(Of Integer)
        Dim selectedIds As New List(Of Integer)()
        If candidates.Count = 0 Then
            Console.WriteLine("当前会话没有可列出的进程。")
            Return selectedIds
        End If

        Console.WriteLine("当前会话中工作集较大的进程：")
        For i = 0 To candidates.Count - 1
            Dim candidate = candidates(i)
            Console.WriteLine($"{i + 1,2}. PID {candidate.Id}  {candidate.Name}  {FormatBytes(candidate.WorkingSet)}")
        Next

        Console.WriteLine("输入序号（逗号分隔），输入 A 选择列表全部，直接回车取消：")
        Dim input = Console.ReadLine()
        If String.IsNullOrWhiteSpace(input) Then
            Return selectedIds
        End If

        If String.Equals(input.Trim(), "A", StringComparison.OrdinalIgnoreCase) Then
            For Each candidate In candidates
                selectedIds.Add(candidate.Id)
            Next
            Return selectedIds
        End If

        For Each value In input.Split(","c)
            Dim index As Integer
            If Integer.TryParse(value.Trim(), index) AndAlso index >= 1 AndAlso index <= candidates.Count Then
                Dim processId = candidates(index - 1).Id
                If Not selectedIds.Contains(processId) Then
                    selectedIds.Add(processId)
                End If
            End If
        Next

        Return selectedIds
    End Function

    Private Function OptimizeMemory(selectedIds As List(Of Integer)) As (Attempted As Integer, Succeeded As Integer, Failed As Integer)
        Dim attempted = 0
        Dim succeeded = 0
        Dim failed = 0

        For Each processId In selectedIds
            attempted += 1
            Try
                Using proc = Process.GetProcessById(processId)
                    If SetProcessWorkingSetSize(proc.Handle, New IntPtr(-1), New IntPtr(-1)) Then
                        succeeded += 1
                    Else
                        failed += 1
                    End If
                End Using
            Catch
                failed += 1
            End Try
        Next

        Return (attempted, succeeded, failed)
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
