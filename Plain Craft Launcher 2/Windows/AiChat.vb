Imports System.IO
Imports System.Net
Imports System.Text
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports Newtonsoft.Json.Linq

Namespace Windows

    Public Class AiChat
        Inherits Window

        Private ReadOnly Cts As New CancellationTokenSource
        Private ReadOnly LabTitle As New TextBlock
        Private ReadOnly LabStatus As New TextBlock
        Private ReadOnly PanChat As New StackPanel
        Private ReadOnly PanScroll As New ScrollViewer
        Private ReadOnly TxtInput As New TextBox
        Private ReadOnly BtnSend As New Button
        Private ReadOnly BtnStop As New Button
        Private ReadOnly BtnSetup As New Button
        Private ReadOnly BtnSettings As New Button
        Private Busy As Boolean = False
        Private SetupBusy As Boolean = False
        Private ServerStarted As Boolean = False
        Private ReadOnly Messages As New JArray
        Private LastProgressTick As Long = 0
        Private UiReady As Boolean = False
        Private ReadOnly SeedQuestion As String

        Public Sub New(Optional SeedQuestion As String = Nothing)
            Me.SeedQuestion = If(SeedQuestion, "")
            Title = "AI 答疑（本地小模型）"
            Width = 720
            Height = 640
            Background = New SolidColorBrush(Color.FromRgb(&HF9, &HFA, &HFC))
            FontFamily = New FontFamily("Microsoft YaHei UI, Segoe UI")
            FontSize = 13
            WindowStartupLocation = WindowStartupLocation.CenterOwner
            '加载外置规则（不存在就先导出内置的，方便用户自己改）
            Try
                EasyAiRules.EnsureRulesFile()
                EasyAiRules.ReloadRules()
            Catch ex As Exception
                Logger.Warn("[AI] 规则加载失败：" & ex.Message)
            End Try
            BuildUi()
            AddHandler Loaded, AddressOf AiChat_Loaded
            AddHandler Closing, AddressOf AiChat_Closing
            EasyAi.StartGuard()
            Messages.Add(NewMessage("system", EasyAi.BuildSystemPrompt(GetInstanceInfo())))
        End Sub

        Private Sub BuildUi()
            Dim Root As New Grid With {.Margin = New Thickness(14)}
            Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
            Root.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
            Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})

            '顶部状态卡
            Dim Header As New Border With {
                .Background = Brushes.White,
                .CornerRadius = New CornerRadius(6),
                .Padding = New Thickness(12, 10, 12, 10),
                .Margin = New Thickness(0, 0, 0, 10)
            }
            Dim HeaderGrid As New Grid()
            HeaderGrid.ColumnDefinitions.Add(New ColumnDefinition())
            HeaderGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
            LabTitle.Text = "AI 答疑"
            LabTitle.FontSize = 15
            LabTitle.FontWeight = FontWeights.Bold
            LabTitle.Foreground = New SolidColorBrush(Color.FromRgb(&H1B, &H3A, &H63))
            LabStatus.Text = "正在准备……"
            LabStatus.Foreground = New SolidColorBrush(Color.FromRgb(&H66, &H66, &H66))
            LabStatus.TextWrapping = TextWrapping.Wrap
            LabStatus.Margin = New Thickness(0, 4, 0, 0)
            Dim HeaderStack As New StackPanel()
            HeaderStack.Children.Add(LabTitle)
            HeaderStack.Children.Add(LabStatus)
            HeaderGrid.Children.Add(HeaderStack)
            StyleButton(BtnSetup, "下载并启动", True)
            BtnSetup.Visibility = Visibility.Collapsed
            BtnSetup.VerticalAlignment = VerticalAlignment.Center
            BtnSetup.Margin = New Thickness(10, 0, 0, 0)
            AddHandler BtnSetup.Click, AddressOf BtnSetup_Click
            Grid.SetColumn(BtnSetup, 1)
            HeaderGrid.Children.Add(BtnSetup)
            StyleButton(BtnSettings, "设置", False)
            BtnSettings.VerticalAlignment = VerticalAlignment.Center
            BtnSettings.Margin = New Thickness(10, 0, 0, 0)
            AddHandler BtnSettings.Click, AddressOf BtnSettings_Click
            Grid.SetColumn(BtnSettings, 2)
            HeaderGrid.Children.Add(BtnSettings)
            Header.Child = HeaderGrid
            Root.Children.Add(Header)


            '聊天区
            Dim ChatBox As New Border With {
                .Background = Brushes.White,
                .CornerRadius = New CornerRadius(6),
                .Padding = New Thickness(4)
            }
            PanChat.Margin = New Thickness(8)
            PanScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            PanScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            PanScroll.Content = PanChat
            ChatBox.Child = PanScroll
            Grid.SetRow(ChatBox, 1)
            Root.Children.Add(ChatBox)

            '输入区
            Dim InputGrid As New Grid With {.Margin = New Thickness(0, 10, 0, 0)}
            InputGrid.ColumnDefinitions.Add(New ColumnDefinition())
            InputGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
            InputGrid.ColumnDefinitions.Add(New ColumnDefinition With {.Width = GridLength.Auto})
            TxtInput.Height = 62
            TxtInput.AcceptsReturn = True
            TxtInput.TextWrapping = TextWrapping.Wrap
            TxtInput.VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            TxtInput.Padding = New Thickness(8, 6, 8, 6)
            TxtInput.VerticalContentAlignment = VerticalAlignment.Top
            AddHandler TxtInput.TextChanged, AddressOf TxtInput_TextChanged
            InputGrid.Children.Add(TxtInput)
            StyleButton(BtnSend, "发送", True)
            BtnSend.Margin = New Thickness(10, 0, 0, 0)
            BtnSend.Height = 62
            BtnSend.MinWidth = 90
            BtnSend.IsEnabled = False
            AddHandler BtnSend.Click, AddressOf BtnSend_Click
            Grid.SetColumn(BtnSend, 1)
            InputGrid.Children.Add(BtnSend)
            StyleButton(BtnStop, "停止", False)
            BtnStop.Margin = New Thickness(8, 0, 0, 0)
            BtnStop.Height = 62
            BtnStop.MinWidth = 80
            BtnStop.Visibility = Visibility.Collapsed
            AddHandler BtnStop.Click, AddressOf BtnStop_Click
            Grid.SetColumn(BtnStop, 2)
            InputGrid.Children.Add(BtnStop)
            Grid.SetRow(InputGrid, 3)
            Root.Children.Add(InputGrid)

            Content = Root
        End Sub

        Private Shared Sub StyleButton(Button As Button, Text As String, Highlight As Boolean)
            Button.Content = Text
            Button.Padding = New Thickness(13, 5, 13, 5)
            Button.BorderThickness = New Thickness(0)
            Button.Foreground = If(Highlight, Brushes.White, New SolidColorBrush(Color.FromRgb(&H33, &H33, &H33)))
            Button.Background = If(Highlight, New SolidColorBrush(Color.FromRgb(&H2B, &H6C, &HD8)), New SolidColorBrush(Color.FromRgb(&HEB, &HEE, &HF3)))
            Button.Cursor = System.Windows.Input.Cursors.Hand
        End Sub

        Private Function NewMessage(Role As String, Content As String) As JObject
            Dim Message As New JObject()
            Message.Add("role", Role)
            Message.Add("content", Content)
            Return Message
        End Function

        Private Function GetInstanceInfo() As String
            Try
                If PageInstanceLeft.Instance IsNot Nothing Then
                    Return $"当前实例：{PageInstanceLeft.Instance.Name}"
                End If
            Catch ex As Exception
            End Try
            Return "当前没有选中游戏实例"
        End Function

        Private Sub AiChat_Closing(sender As Object, e As System.ComponentModel.CancelEventArgs)
            Try
                Cts.Cancel()
                EasyAi.StopServer()
            Catch ex As Exception
            End Try
        End Sub

        Private Async Sub AiChat_Loaded(sender As Object, e As RoutedEventArgs)
            AddBubble("你好，我是启动器自带的答疑助手。" & vbCrLf &
                      "常见报错会先用内置规则直接回答（现在有 " & EasyAiRules.RuleCount() & " 条，" & EasyAiRules.RulesSource & "，不用下载模型）；" & vbCrLf &
                      "其它问题由本地小模型回答，完全在你电脑上跑，不联网。" & vbCrLf &
                      "可以问我：怎么装游戏、报错是什么意思、这个按钮干什么的、推荐装什么模组或光影。", False)
            Await RefreshStateAsync()
            If SeedQuestion <> "" Then
                TxtInput.Text = SeedQuestion
                Await Task.Delay(250)
                SendCurrent()
            End If
        End Sub

        Private Async Function RefreshStateAsync() As Task
            If Not EasyAi.RuntimeReady() OrElse Not EasyAi.ModelReady() Then
                Dim ModelText = If(EasyAi.UseSmallModel(), "约 400 MB（轻量版，适合 8G 内存）", "约 1.1 GB（标准版，答得更准）")
                LabStatus.Text = $"第一次使用需要下载 AI 运行库（约 24 MB）和模型 {ModelText}，下载完就能离线用。"
                BtnSetup.Visibility = Visibility.Visible
                Await Task.CompletedTask
                Exit Function
            End If
            BtnSetup.Visibility = Visibility.Collapsed
            If EasyAi.ServerRunning() Then
                LabStatus.Text = "AI 已就绪，直接问吧。（游戏运行时它会自动退出，不占内存）"
                Exit Function
            End If
            LabStatus.Text = "正在启动本地 AI 服务……"
            Try
                Await Task.Run(Sub() EasyAi.StartServer())
                ServerStarted = True
                LabStatus.Text = "AI 已就绪，直接问吧。（游戏运行时它会自动退出，不占内存）"
            Catch ex As Exception
                LabStatus.Text = "AI 服务启动失败：" & ex.Message
                Logger.Error(ex, "启动本地 AI 服务失败")
            End Try
        End Function

        Private Async Sub BtnSetup_Click(sender As Object, e As RoutedEventArgs)
            If SetupBusy Then Exit Sub
            SetupBusy = True
            BtnSetup.IsEnabled = False
            Try
                If Not EasyAi.RuntimeReady() Then
                    LabStatus.Text = "正在下载 AI 运行库……"
                    Await Task.Run(Sub() EasyAi.InstallRuntime(Sub(done, total) ReportDownload("AI 运行库", done, total)))
                End If
                If Not EasyAi.ModelReady() Then
                    LabStatus.Text = "正在下载 AI 模型（第一次会比较久）……"
                    Await Task.Run(Sub() EasyAi.InstallModel(Sub(done, total) ReportDownload("AI 模型", done, total)))
                End If
                BtnSetup.Visibility = Visibility.Collapsed
                Await RefreshStateAsync()
            Catch ex As Exception
                LabStatus.Text = "下载失败：" & ex.Message & "（可以稍后再点一次）"
                Logger.Error(ex, "下载 AI 组件失败")
                BtnSetup.IsEnabled = True
            Finally
                SetupBusy = False
                If BtnSetup.Visibility = Visibility.Visible Then BtnSetup.IsEnabled = True
            End Try
        End Sub

        Private Sub ReportDownload(Name As String, Done As Long, Total As Long)
            Dim NowTick = Environment.TickCount
            If NowTick - LastProgressTick < 300 AndAlso Done <> Total Then Exit Sub
            LastProgressTick = NowTick
            Dim Text As String
            If Total > 0 Then
                Text = $"正在下载{Name}：{Done \ 1024 \ 1024} / {Total \ 1024 \ 1024} MB（{Done * 100.0 / Total:0}%）"
            Else
                Text = $"正在下载{Name}：{Done \ 1024 \ 1024} MB"
            End If
            RunInUi(Sub() LabStatus.Text = Text)
        End Sub

        Private Sub TxtInput_TextChanged(sender As Object, e As TextChangedEventArgs)
            BtnSend.IsEnabled = Not Busy AndAlso TxtInput.Text.Trim() <> ""
        End Sub

        Private Async Sub BtnSend_Click(sender As Object, e As RoutedEventArgs)
            SendCurrent()
        End Sub

        Private Async Sub SendCurrent()
            If Busy Then Exit Sub
            Dim Question = TxtInput.Text.Trim()
            If Question = "" Then Exit Sub
            '先从内置规则库找答案：命中就直接回答，不需要启动本地模型
            Dim Rule As EasyAiRules.AiRule = EasyAiRules.MatchRule(Question)
            If Rule IsNot Nothing Then
                TxtInput.Text = ""
                AddBubble(Question, True)
                AddBubble("【内置规则】" & Rule.Title & vbCrLf & vbCrLf & Rule.Answer, False)
                Messages.Add(NewMessage("user", Question))
                Messages.Add(NewMessage("assistant", Rule.Answer))
                PanScroll.ScrollToEnd()
                Exit Sub
            End If
            '再从内置资料库里检索：命中就优先用资料，模型没下载也能答
            Dim Hits = EasyAiKb.SearchKb(Question, 3)
            If Not EasyAi.ServerRunning() Then
                If Hits.Count > 0 Then
                    TxtInput.Text = ""
                    AddBubble(Question, True)
                    AddBubble("【内置资料】" & Hits(0).Title & vbCrLf & vbCrLf & Hits(0).Text, False)
                    Messages.Add(NewMessage("user", Question))
                    Messages.Add(NewMessage("assistant", Hits(0).Text))
                    PanScroll.ScrollToEnd()
                Else
                    AddBubble("AI 服务还没启动，先点上面的「下载并启动」；已经把内置资料都找过了，没找到相关答案。", False)
                End If
                Exit Sub
            End If
            TxtInput.Text = ""
            Busy = True
            BtnSend.IsEnabled = False
            BtnStop.Visibility = Visibility.Visible
            AddBubble(Question, True)
            Messages.Add(NewMessage("user", Question))
            '把检索到的资料拼进系统提示，要求只依据资料回答
            If Messages.Count > 0 Then
                Dim SysText As String = EasyAi.BuildSystemPrompt(GetInstanceInfo())
                If Hits.Count > 0 Then
                    SysText &= vbCrLf & vbCrLf & "参考资料（回答时优先依据这些资料；资料没写到的就说不知道，不要编造）：" & vbCrLf & EasyAiKb.BuildContext(Hits)
                End If
                Messages(0) = NewMessage("system", SysText)
            End If
            Dim Bubble = AddBubble("", False)
            Try
                Dim Answer = Await EasyAi.AskAsync(Messages, Sub(delta) RunInUi(Sub() Bubble.Text &= delta), Cts.Token)
                If Answer.Trim() = "" Then Bubble.Text = "（模型没有回答，换个问法试试）"
                Messages.Add(NewMessage("assistant", Answer))
            Catch ex As Exception
                Bubble.Text = "出错了：" & ex.Message
                Logger.Error(ex, "AI 对话失败")
            Finally
                Busy = False
                BtnStop.Visibility = Visibility.Collapsed
                BtnSend.IsEnabled = TxtInput.Text.Trim() <> ""
                PanScroll.ScrollToEnd()
            End Try
        End Sub

        Private Sub BtnStop_Click(sender As Object, e As RoutedEventArgs)
            Cts.Cancel()
            Busy = False
            BtnStop.Visibility = Visibility.Collapsed
        End Sub

        Private Async Sub BtnSettings_Click(sender As Object, e As RoutedEventArgs)
            BtnSettings.IsEnabled = False
            Try
                Dim Dialog As New Windows.AiSettings With {.Owner = Me}
                Dialog.ShowDialog()
                Await RefreshStateAsync()
            Catch ex As Exception
                Logger.Error(ex, "打开 AI 设置失败")
            Finally
                BtnSettings.IsEnabled = True
            End Try
        End Sub

        Private Function AddBubble(Text As String, IsUser As Boolean) As TextBlock
            Dim Content As New TextBlock With {.Text = Text, .TextWrapping = TextWrapping.Wrap, .MaxWidth = 520}
            If IsUser Then Content.Foreground = Brushes.White
            Dim Box As New Border With {
                .Child = Content,
                .CornerRadius = New CornerRadius(6),
                .Padding = New Thickness(12, 9, 12, 9),
                .Margin = New Thickness(0, 4, 0, 4),
                .MaxWidth = 560,
                .Background = If(IsUser, New SolidColorBrush(Color.FromRgb(&H2B, &H6C, &HD8)), New SolidColorBrush(Color.FromRgb(&HF0, &HF3, &HF8))),
                .HorizontalAlignment = If(IsUser, HorizontalAlignment.Right, HorizontalAlignment.Left)
            }
            PanChat.Children.Add(Box)
            PanScroll.ScrollToEnd()
            Return Content
        End Function

    End Class

End Namespace
