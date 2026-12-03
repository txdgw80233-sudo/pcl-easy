Imports System.IO

''' <summary>
''' 导出诊断 / 求助包：把日志、崩溃报告、配置和附加说明打成一个 zip。
''' </summary>
Public Module EasyDiag

    ''' <summary>
    ''' 优先导出到桌面；桌面不可写就放到游戏文件夹下的 PCL导出。
    ''' </summary>
    Public Function GetExportFolder() As String
        Try
            Dim Desktop As String = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            If Not String.IsNullOrEmpty(Desktop) AndAlso Directory.Exists(Desktop) Then
                Dim TestFile As String = Path.Combine(Desktop, ".pcl_write_test")
                Try
                    File.WriteAllText(TestFile, "1")
                    File.Delete(TestFile)
                    Return Desktop
                Catch
                End Try
            End If
        Catch
        End Try
        Dim Fallback As String = Path.Combine(McFolderSelected, "PCL导出")
        Directory.CreateDirectory(Fallback)
        Return Fallback
    End Function

    Public Sub CollectFiles(Folder As String, Prefix As String, Files As Dictionary(Of String, String))
        If Not Directory.Exists(Folder) Then Return
        For Each FilePath As String In Directory.GetFiles(Folder, "*", SearchOption.AllDirectories)
            Files(Prefix & "\" & FilePath.Substring(Folder.Length)) = FilePath
        Next
    End Sub

    ''' <summary>
    ''' 打包诊断信息。ExtraFiles 的键是包内路径，值是本机文件路径。
    ''' 返回生成的 zip 完整路径；没有可打包的内容时抛异常。
    ''' </summary>
    Public Function Export(Optional ExtraFiles As Dictionary(Of String, String) = Nothing,
                           Optional FileNamePrefix As String = "PCL诊断包_") As String
        Dim Files As New Dictionary(Of String, String)
        CollectFiles(Path.Combine(McFolderSelected, "logs"), "logs", Files)
        CollectFiles(Path.Combine(McFolderSelected, "crash-reports"), "crash-reports", Files)
        Dim PclIni As String = Path.Combine(McFolderSelected, "PCL.ini")
        If File.Exists(PclIni) Then Files("PCL.ini") = PclIni
        Dim SetupPath As String = Paths.Base & "PCL\Setup.ini"
        If File.Exists(SetupPath) Then Files("Setup.ini") = SetupPath
        If ExtraFiles IsNot Nothing Then
            For Each Pair In ExtraFiles
                Files(Pair.Key) = Pair.Value
            Next
        End If
        If Files.Count = 0 Then Throw New Exception("没有可打包的内容")
        Dim Target As String = Path.Combine(GetExportFolder(), FileNamePrefix & Now.ToString("yyyyMMdd_HHmmss") & ".zip")
        FileUtils.CreateZipFromFiles(Target, Files)
        Logger.Info("[诊断] 已导出 " & Files.Count & " 个文件：" & Target)
        Return Target
    End Function

    ''' <summary>最近一次被记住的报错，供登录弹窗等场景复用。</summary>
    Public LastErrorTitle As String = ""
    Public LastErrorDetail As String = ""

    Public Sub RememberError(Title As String, Detail As String)
        If String.IsNullOrEmpty(Detail) Then Return
        LastErrorTitle = Title
        LastErrorDetail = Detail
    End Sub

    Public Function HasLastError() As Boolean
        Return Not String.IsNullOrEmpty(LastErrorDetail)
    End Function

    ''' <summary>
    ''' 一键求助：复制完整报错、打包诊断信息、弹窗提醒发给别人。
    ''' CloseCurrent 会在提醒前调用，用来先关掉当前的报错/登录弹窗。
    ''' </summary>
    Public Sub RequestHelp(Title As String, Detail As String, CloseCurrent As Action)
        Dim Stamp As String = Now.ToString("yyyyMMdd_HHmmss")
        Dim TempFile As String = Path.Combine(Path.GetTempPath(), "PCL报错信息_" & Stamp & ".txt")
        Try
            File.WriteAllText(TempFile, Title & vbCrLf & vbCrLf & Detail, System.Text.Encoding.UTF8)
        Catch ex As Exception
            Logger.Warn(ex, "写入报错信息文件失败")
        End Try
        Dim Copied As Boolean = False
        Try
            Clipboard.SetText(Title & vbCrLf & vbCrLf & Detail)
            Copied = True
        Catch ex As Exception
            Logger.Warn(ex, "复制报错文字失败")
        End Try
        Dim Package As String = ""
        Dim TextFile As String = ""
        Dim PackageError As String = ""
        Try
            Dim Extra As New Dictionary(Of String, String)
            If File.Exists(TempFile) Then Extra("报错信息.txt") = TempFile
            Package = Export(Extra, "PCL求助包_")
            '顺手在同一个位置放一份纯文字版，方便直接打开看
            Try
                TextFile = Path.ChangeExtension(Package, ".txt")
                File.Copy(TempFile, TextFile, True)
            Catch ex As Exception
                TextFile = ""
            End Try
        Catch ex As Exception
            PackageError = ex.Message
            Logger.Warn(ex, "导出求助包失败")
        End Try
        Dim Msg As String = "接下来把下面这些发给帮你的人就行：" & vbCrLf & vbCrLf
        Msg &= If(Copied, "1. 错误代码：已经复制到剪贴板，直接在聊天窗口粘贴。" & vbCrLf,
                         "1. 错误代码：没能自动复制，可以点「复制文字」手动复制。" & vbCrLf)
        Dim OnDesktop As Boolean = False
        If Package <> "" Then
            OnDesktop = Package.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase)
            If OnDesktop Then
                Msg &= "2. 已放到桌面的文件：" & vbCrLf
                Msg &= "   · " & Path.GetFileName(Package) & "（日志 + 这份报错）" & vbCrLf
                If TextFile <> "" Then Msg &= "   · " & Path.GetFileName(TextFile) & "（纯文字版，双击就能看）" & vbCrLf
            Else
                Msg &= "2. 桌面写不进去，已经放到这里：" & vbCrLf
                Msg &= "   " & Package & vbCrLf
                If TextFile <> "" Then Msg &= "   " & TextFile & vbCrLf
            End If
        Else
            Msg &= "2. 求助包：这次没能生成（" & PackageError & "）。" & vbCrLf & "   可以把这份报错文字直接发出去，或到「设置 → 其他 → 百宝箱 → 导出诊断包」手动导一次。"
        End If
        Msg &= vbCrLf & "对方一般看这些就能判断问题。"
        If CloseCurrent IsNot Nothing Then CloseCurrent()
        Dim Result As Integer
        If Package <> "" Then
            Result = MyMsgBox(Msg, "求助信息已准备好", "打开文件夹", "知道了")
        Else
            Result = MyMsgBox(Msg, "求助信息已准备好", "知道了")
        End If
        If Result = 1 AndAlso Package <> "" Then
            Try
                Process.Start("explorer.exe", "/select,""" & Package & """")
            Catch ex As Exception
                Logger.Warn(ex, "打开求助包文件夹失败")
            End Try
        End If
    End Sub

End Module
