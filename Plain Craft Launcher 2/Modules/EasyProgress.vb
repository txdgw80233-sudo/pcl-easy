Imports System.Threading

''' <summary>
''' 把 PCL 内部的下载/安装进度翻译成一句人话，例如「正在下载 assets/xxx.jar（3/120）45%」。
''' </summary>
Public Module EasyProgress

    ''' <summary>状态文本回调（在 UI 线程上调用）。</summary>
    Public ProgressCallback As Action(Of String)

    Private Function Report(Text As String) As Boolean
        If Text = "" Then Return False
        Dim Cb = ProgressCallback
        If Cb IsNot Nothing Then RunInUi(Sub() Cb(Text))
        Return True
    End Function

    ''' <summary>观察任务栏里的安装任务，直到没有任务在跑。</summary>
    Public Sub WatchTaskbar(Optional OnDone As Action = Nothing)
        RunInNewThread(
            Sub()
                '开始安装后任务可能延迟一两秒才出现在任务栏里，先等它出现，避免误判「已完成」
                Dim IdleCount As Integer = 0
                Dim SawBusy As Boolean = False
                Dim StartedAt As Date = Now
                Do While True
                    Dim Task = Nothing
                    For Each Item In LoaderTaskbar
                        If Item.State = LoadState.Loading OrElse Item.State = LoadState.Waiting Then
                            Task = Item
                            Exit For
                        End If
                    Next
                    If Task Is Nothing Then
                        If SawBusy Then
                            IdleCount += 1
                            If IdleCount >= 3 Then Exit Do
                        ElseIf (Now - StartedAt).TotalSeconds >= 6 Then
                            IdleCount += 1
                            If IdleCount >= 3 Then Exit Do
                        End If
                    Else
                        IdleCount = 0
                        SawBusy = True
                        Report(DescribeLoader(Task))
                    End If
                    Thread.Sleep(600)
                Loop
                RunInUi(Sub()
                            If OnDone IsNot Nothing Then OnDone()
                        End Sub)
            End Sub, "Easy Progress Watch")
    End Sub

    ''' <summary>观察指定加载器（例如 Mod 下载）。</summary>
    Public Sub WatchLoader(Loader As LoaderBase)
        RunInNewThread(
            Sub()
                Do While Loader.State = LoadState.Loading OrElse Loader.State = LoadState.Waiting
                    Report(DescribeLoader(Loader))
                    Thread.Sleep(600)
                Loop
            End Sub, "Easy Progress Watch")
    End Sub

    ''' <summary>把一个加载器当前在做什么翻译成一句话。</summary>
    Public Function DescribeLoader(Loader As LoaderBase) As String
        If Loader Is Nothing Then Return ""
        Try
            Dim Combo = TryCast(Loader, LoaderCombo(Of String))
            If Combo IsNot Nothing Then
                Dim Child As LoaderBase = Nothing
                For Each Item In Combo.Loaders
                    If Item.State = LoadState.Loading Then
                        Child = Item
                        Exit For
                    End If
                Next
                If Child IsNot Nothing Then
                    Dim ChildText = DescribeLoader(Child)
                    If ChildText <> "" Then Return ChildText
                End If
            End If
            Dim Download = TryCast(Loader, LoaderDownload)
            If Download IsNot Nothing Then
                Dim Total As Integer = 0
                Dim Index As Integer = 0
                Dim Current As NetFile = Nothing
                Dim CurrentIndex As Integer = 0
                For Each File In Download.Files
                    Total += 1
                    If File.Progress < 1 Then
                        Index += 1
                        If Current Is Nothing Then
                            Current = File
                            CurrentIndex = Total
                        End If
                    End If
                Next
                If Current IsNot Nothing Then
                    Dim Name = IO.Path.GetFileName(Current.LocalPath)
                    Dim Percent = If(Current.Progress <= 0, "", $" {Current.Progress:P0}")
                    Return $"正在下载 {Name}（第 {CurrentIndex} / {Total} 个文件）{Percent}"
                End If
                Return "正在准备下载……"
            End If
            Dim PercentAll = If(Loader.Progress <= 0, "", $" {Loader.Progress:P0}")
            If Loader.Name <> "" Then Return $"正在{Loader.Name}{PercentAll}"
            Return "正在处理……"
        Catch ex As Exception
            Return ""
        End Try
    End Function
End Module
