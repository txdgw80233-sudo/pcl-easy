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

End Module
