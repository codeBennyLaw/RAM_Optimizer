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

    <DllImport("kernel32.dll")>
    Private Function GetCurrentProcess() As IntPtr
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

            Console.WriteLine("正在尝试回收进程工作集...")
            Console.WriteLine()
            Dim cleanup = OptimizeMemory()

            System.Threading.Thread.Sleep(1000)
            Dim after = GetMemoryInfo()
            Dim freed = after.Available - before.Available

            Console.WriteLine("优化后内存状态：")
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

    Private Function OptimizeMemory() As (Attempted As Integer, Succeeded As Integer, Failed As Integer)
        Dim attempted = 0
        Dim succeeded = 0
        Dim failed = 0
        Dim hProcess = GetCurrentProcess()
        attempted += 1
        If SetProcessWorkingSetSize(hProcess, New IntPtr(-1), New IntPtr(-1)) Then
            succeeded += 1
        Else
            failed += 1
        End If

        For Each proc In Process.GetProcesses()
            Try
                If proc.Id = 0 OrElse proc.Id = 4 OrElse proc.Id = Process.GetCurrentProcess().Id Then
                    Continue For
                End If

                attempted += 1
                If SetProcessWorkingSetSize(proc.Handle, New IntPtr(-1), New IntPtr(-1)) Then
                    succeeded += 1
                Else
                    failed += 1
                End If
            Catch
                failed += 1
            Finally
                proc.Dispose()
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
