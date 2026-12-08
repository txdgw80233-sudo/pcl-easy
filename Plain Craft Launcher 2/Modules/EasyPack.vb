Imports System.IO
Imports System.Text.RegularExpressions

''' <summary>
''' 小白版：外部整合包一键导入（zip / mrpack）。
''' </summary>
Public Module EasyPack

    Public Sub ImportPack()
        If RestrictMcDownload Then
            Hint("为遵守相关法律法规，本启动器不再提供 MC 下载功能。", HintType.Red)
            Return
        End If

        Dim File As String = Dialogs.SelectFile("选择整合包（zip / mrpack）", False, filter:={({"zip", "mrpack", "rar"}, "整合包文件")}).FirstOrDefault()
        If String.IsNullOrEmpty(File) Then Return
        If Not IO.File.Exists(File) Then
            Hint("找不到这个文件：" & File, HintType.Red)
            Return
        End If
        If Path.GetExtension(File).ToLower() = ".rar" Then
            MyMsgBox("rar 格式的整合包读不了，需要先解压，再把里面的文件夹重新压成 zip 再导入。" & vbCrLf & vbCrLf &
                     "如果你拿到的是「启动器 + 游戏」的整合包，直接解压双击里面的启动器也可以。", "这个格式不行", "知道了")
            Return
        End If

        Dim Name As String = PackNameFromFile(File)
        Hint("正在导入整合包「" & Name & "」，请稍等……")
        Dim InstallLoader As LoaderCombo(Of String) = ModpackInstall(File, Name)
        Dim Watch As New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 0, 500)}
        AddHandler Watch.Tick,
            Sub()
                If InstallLoader.State = LoadState.Loading OrElse InstallLoader.State = LoadState.Waiting Then Exit Sub
                Watch.Stop()
                If InstallLoader.State = LoadState.Finished Then
                    Hint("整合包已导入：" & Name, HintType.Green)
                    Dim SelectTimer As New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 2, 500)}
                    AddHandler SelectTimer.Tick,
                        Sub()
                            SelectTimer.Stop()
                            RunInNewThread(
                            Sub()
                                For i As Integer = 1 To 5
                                    Try
                                        McInstanceListLoader.WaitForExit(IsForceRestart:=(i > 1))
                                    Catch
                                    End Try
                                    If McInstanceList.Count > 0 Then Exit For
                                    Threading.Thread.Sleep(1500)
                                Next
                                RunInUi(
                                Sub()
                                    Try
                                        Dim NewInstance As New McInstance(Name)
                                        If IO.File.Exists(NewInstance.PathVersion & NewInstance.Name & ".json") Then
                                            McInstanceSelected = NewInstance
                                            FrmMain.PageChange(FormMain.PageType.Launch)
                                        End If
                                    Catch ex As Exception
                                        Logger.Warn("导入后切换版本失败：" & ex.Message)
                                    End Try
                                End Sub)
                            End Sub, "EasyPack Select")
                        End Sub
                    SelectTimer.Start()
                Else
                    Logger.Warn("导入整合包未完成，状态：" & InstallLoader.State.ToString())
                End If
            End Sub
        Watch.Start()
    End Sub

    ''' <summary>用文件名当版本名，清理掉非法字符。</summary>
    Private Function PackNameFromFile(File As String) As String
        Dim N As String = Path.GetFileNameWithoutExtension(File)
        If String.IsNullOrWhiteSpace(N) Then N = ""
        N = Regex.Replace(N, "[\\/:*?""<>|]", "").Trim()
        If N.Length > 24 Then N = N.Substring(0, 24)
        If N = "" Then N = "整合包_" & Now.ToString("MMddHHmm")
        Return N
    End Function

End Module
