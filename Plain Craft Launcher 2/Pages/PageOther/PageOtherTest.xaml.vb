Imports System.IO

Public Class PageOtherTest

    Public Shared Sub StartCustomDownload(Url As String, FileName As String, Optional Folder As String = Nothing)
        Hint("请到「下载 → 整合包 / 资源包」里搜索，或直接把 zip 拖进启动器。")
    End Sub

    Public Shared Sub Jrrp()
        Hint("这里是百宝箱：常用的修修工具都在这。", HintType.Blue)
    End Sub

    Public Shared Sub RubbishClear()
        Dim Count As Integer
        For Each Folder As String In {"logs", "crash-reports"}
            Dim FullPath As String = Path.Combine(McFolderSelected, Folder)
            If Not Directory.Exists(FullPath) Then Continue For
            For Each FilePath As String In Directory.GetFiles(FullPath)
                Try
                    File.Delete(FilePath)
                    Count += 1
                Catch
                End Try
            Next
        Next
        Hint("已清理 " & Count & " 个日志文件。", HintType.Green)
    End Sub

    Public Shared Sub MemoryOptimize(ShowHint As Boolean)
        Dim Text As String = EasyMemory.Optimize()
        If ShowHint Then Hint(Text, HintType.Green)
    End Sub

    Public Shared Sub MemoryOptimizeInternal(ShowHint As Boolean)
        MemoryOptimize(ShowHint)
    End Sub

    Public Shared Function GetRandomCave() As String
        Return ""
    End Function

    Public Shared Function GetRandomHint() As String
        Return "遇到问题就点「AI 答疑」，把报错粘进去。"
    End Function

    Public Shared Function GetRandomPresetHint() As String
        Return "不知道装什么：下载 → 一键安装 → 加模组 → 开始安装。"
    End Function

    Private Sub SetStatus(Text As String)
        Try
            LabToolboxStatus.Text = Text
        Catch
        End Try
    End Sub

    Private Function GetExportFolder() As String
        Try
            Dim Desktop As String = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            If Not String.IsNullOrWhiteSpace(Desktop) AndAlso Directory.Exists(Desktop) Then
                Dim TestFile As String = Path.Combine(Desktop, ".pcl_write_test")
                File.WriteAllText(TestFile, "test")
                File.Delete(TestFile)
                Return Desktop
            End If
        Catch
        End Try
        Dim Fallback As String = Path.Combine(McFolderSelected, "PCL导出")
        Directory.CreateDirectory(Fallback)
        Return Fallback
    End Function

    Private Sub ShowDoneWithFolder(Title As String, Msg As String, TargetPath As String)
        If MyMsgBox(Msg, Title, "打开文件夹", "知道了") = 1 Then
            Try
                If Directory.Exists(TargetPath) Then
                    Process.Start("explorer.exe", """" & TargetPath & """")
                Else
                    Process.Start("explorer.exe", "/select,""" & TargetPath & """")
                End If
            Catch
            End Try
        End If
    End Sub

    Private Sub BtnOpenFolder_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            Process.Start("explorer.exe", """" & McFolderSelected & """")
            SetStatus("已打开：" & McFolderSelected)
        Catch ex As Exception
            Hint("打开失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnBackup_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            Dim SavesPath As String = Path.Combine(McFolderSelected, "saves")
            If Not Directory.Exists(SavesPath) Then
                Hint("还没有存档，进游戏建一个世界后再来备份吧。", HintType.Blue)
                Return
            End If
            Dim Files As New Dictionary(Of String, String)
            For Each FilePath As String In Directory.GetFiles(SavesPath, "*", SearchOption.AllDirectories)
                Files("saves\" & FilePath.Substring(SavesPath.Length).TrimStart("\"c)) = FilePath
            Next
            If Files.Count = 0 Then
                Hint("存档文件夹是空的。", HintType.Blue)
                Return
            End If
            Dim Target As String = Path.Combine(GetExportFolder(), "MC存档备份_" & Now.ToString("yyyyMMdd_HHmmss") & ".zip")
            SetStatus("正在备份 " & Files.Count & " 个文件……")
            FileUtils.CreateZipFromFiles(Target, Files)
            SetStatus("备份完成：" & Target)
            Dim OnDesktop As Boolean = Target.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase)
            Dim Msg As String = If(OnDesktop, "存档已经备份到桌面：" & vbCrLf & Path.GetFileName(Target),
                                   "桌面写不进去，存档已经备份到这里：" & vbCrLf & Target)
            Msg &= vbCrLf & vbCrLf & "恢复时把压缩包里的 saves 文件夹复制回游戏目录即可。"
            ShowDoneWithFolder("存档备份完成", Msg, Target)
        Catch ex As Exception
            Hint("备份失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnCleanLogs_Click(sender As Object, e As MouseButtonEventArgs)
        If MyMsgBox("会删除游戏文件夹里的日志和崩溃报告，不会动存档和 Mod。确定清理吗？", "清理日志", "取消", "清理") <> 2 Then Return
        RubbishClear()
        SetStatus("日志已清理。")
    End Sub

    Private Sub BtnDiag_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            SetStatus("正在打包日志……")
            Dim Target As String = Export()
            SetStatus("诊断包已导出：" & Target)
            ShowDoneWithFolder("导出完成", "诊断包已经放到这里：" & vbCrLf & Target & vbCrLf & vbCrLf & "遇到问题把这个文件发给帮你的人就行。", Target)
        Catch ex As Exception
            Hint("导出诊断包失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnMemory_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            SetStatus("正在清理内存……")
            RunInNewThread(
                Sub()
                    Dim Text As String
                    Try
                        Text = EasyMemory.Optimize()
                    Catch ex As Exception
                        Logger.Error(ex, "内存清理失败")
                        Text = "清理失败：" & ex.Message
                    End Try
                    RunInUi(Sub()
                                SetStatus(Text)
                                Hint(Text, HintType.Green)
                            End Sub)
                End Sub, "Toolbox Memory")
        Catch ex As Exception
            Hint("清理内存失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    '反射调用：这些窗口/模块在 XAML 编译的临时工程里不可见，只能在运行时按名字找
    Private Sub RunShared(TypeName As String, MethodName As String)
        Dim T = Reflection.Assembly.GetExecutingAssembly().GetType("PCL.Windows." & TypeName)
        If T Is Nothing Then Throw New Exception("找不到 " & TypeName)
        T.GetMethod(MethodName, Reflection.BindingFlags.Public Or Reflection.BindingFlags.Static).Invoke(Nothing, Nothing)
    End Sub

    Private Sub BtnAi_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            Dim T = Reflection.Assembly.GetExecutingAssembly().GetType("PCL.Windows.AiChat")
            Logger.Info("百宝箱：AI 类型=" & If(T Is Nothing, "Nothing", T.FullName))
            If T Is Nothing Then Throw New Exception("找不到 AI 窗口")
            Dim W = CType(Activator.CreateInstance(T, New Object() {Nothing}), System.Windows.Window)
            W.Show()
            Logger.Info("百宝箱：AI 窗口已打开")
        Catch ex As Exception
            Logger.Error(ex, "百宝箱：打开 AI 答疑失败")
            Hint("打开 AI 答疑失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnTour_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            RunShared("EasyTour", "StartTour")
        Catch ex As Exception
            Hint("打开教程失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnCmd_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            RunShared("CommandStudio", "ToggleStudio")
        Catch ex As Exception
            Hint("打开指令工坊失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnLink_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            RunShared("EasyLinkWindow", "ShowLink")
        Catch ex As Exception
            Hint("打开联机窗口失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnImport_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            ImportPack()
        Catch ex As Exception
            Hint("打开导入失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

    Private Sub BtnL10n_Click(sender As Object, e As MouseButtonEventArgs)
        Try
            RunQuick()
        Catch ex As Exception
            Hint("启动汉化失败：" & ex.Message, HintType.Red)
        End Try
    End Sub

End Class
