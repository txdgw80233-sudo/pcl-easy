Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Threading

Namespace Windows

    ''' <summary>
    ''' 和朋友联机：填樱花穿透访问密钥 → 选隧道 → 开房间 → 复制地址给朋友。
    ''' </summary>
    Public Class EasyLinkWindow
        Inherits Window

        Private Shared Instance As EasyLinkWindow

        Private ReadOnly TxtToken As New MyTextBox
        Private ReadOnly CmbTunnel As New MyComboBox
        Private ReadOnly TxtPort As New MyTextBox
        Private ReadOnly LabStatus As New TextBlock
        Private ReadOnly LabAddress As New TextBlock
        Private ReadOnly TxtLog As New TextBox
        Private ReadOnly BtnStart As New MyButton
        Private ReadOnly BtnStop As New MyButton
        Private ReadOnly BtnRefresh As New MyButton
        Private ReadOnly BtnCopy As New MyButton
        Private ReadOnly BtnDetect As New MyButton
        Private ReadOnly BtnCreate As New MyButton
        Private ReadOnly Timer As New DispatcherTimer
        Private Tunnels As New List(Of EasyLink.TunnelInfo)

        Public Sub New()
            Title = "和朋友联机（樱花穿透）"
            Width = 620
            Height = 640
            MinWidth = 560
            MinHeight = 560
            WindowStartupLocation = WindowStartupLocation.CenterOwner
            FontFamily = New FontFamily("Microsoft YaHei UI, Segoe UI")
            FontSize = 13
            Me.SetResourceReference(Window.BackgroundProperty, "ColorBrush8")
            BuildUi()
            AddHandler Loaded, Sub(s, e) LoadState()
            AddHandler Closed, Sub(s, e) Instance = Nothing
            Timer.Interval = TimeSpan.FromSeconds(1)
            AddHandler Timer.Tick, Sub(s, e) RefreshStatus()
            AddHandler Timer.Tick, Sub(s, e) RefreshLog()
        End Sub

        Public Shared Sub ShowLink()
            Try
                If Instance Is Nothing Then
                    Instance = New EasyLinkWindow()
                    Instance.Show()
                Else
                    Instance.Show()
                    Instance.Activate()
                End If
                Logger.Info("联机窗口已打开")
            Catch ex As Exception
                Logger.Error(ex, "打开联机窗口失败")
                Hint("打开联机窗口失败：" & ex.Message)
            End Try
        End Sub

        Private Function NewLabel(Text As String, Bold As Boolean) As TextBlock
            Dim T As New TextBlock With {.Text = Text, .Margin = New Thickness(0, 0, 0, 6), .TextWrapping = TextWrapping.Wrap}
            If Bold Then T.FontWeight = FontWeights.Bold
            T.SetResourceReference(TextBlock.ForegroundProperty, If(Bold, "ColorBrush1", "ColorBrushGray2"))
            Return T
        End Function

        Private Function NewCard() As Border
            Dim B As New Border With {.CornerRadius = New CornerRadius(8), .Padding = New Thickness(14, 12, 14, 12), .Margin = New Thickness(0, 0, 0, 10)}
            B.SetResourceReference(Border.BackgroundProperty, "ColorBrush7")
            Return B
        End Function

        Private Sub StyleButton(B As MyButton, Text As String, Width As Double)
            B.Text = Text
            B.Width = Width
            B.Height = 32
            B.Margin = New Thickness(0, 0, 8, 0)
        End Sub

        Private Sub BuildUi()
            Dim Root As New ScrollViewer With {.VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .Padding = New Thickness(18, 16, 18, 16)}
            Dim Pan As New StackPanel()
            Root.Content = Pan

            Dim TitleBlock = NewLabel("和朋友联机", True)
            TitleBlock.FontSize = 22
            Pan.Children.Add(TitleBlock)
            Pan.Children.Add(NewLabel("原理：把你在游戏里开的「局域网房间」通过樱花穿透映射到公网，朋友复制地址就能进。", False))

            '第 1 步：密钥
            Dim Card1 = NewCard()
            Dim P1 As New StackPanel()
            P1.Children.Add(NewLabel("第一步 · 填樱花穿透的访问密钥", True))
            P1.Children.Add(NewLabel("到 natfrp.com 登录后，在「用户信息」页点「查看访问密钥」复制过来。密钥只存在本机。", False))
            TxtToken.Width = 360
            TxtToken.Height = 30
            TxtToken.HintText = "粘贴访问密钥"
            TxtToken.HorizontalAlignment = HorizontalAlignment.Left
            P1.Children.Add(TxtToken)
            Dim Row1 As New StackPanel With {.Orientation = Orientation.Horizontal, .Margin = New Thickness(0, 10, 0, 0)}
            Dim BtnSave As New MyButton
            StyleButton(BtnSave, "保存并读取隧道", 150)
            AddHandler BtnSave.Click, Sub(s, e) SaveToken()
            Dim BtnWeb As New MyButton
            StyleButton(BtnWeb, "打开官网", 100)
            AddHandler BtnWeb.Click, Sub(s, e) OpenWebsite("https://www.natfrp.com/user/profile")
            Row1.Children.Add(BtnSave)
            Row1.Children.Add(BtnWeb)
            P1.Children.Add(Row1)
            Card1.Child = P1
            Pan.Children.Add(Card1)

            '第 2 步：隧道
            Dim Card2 = NewCard()
            Dim P2 As New StackPanel()
            P2.Children.Add(NewLabel("第二步 · 选一条联机隧道", True))
            P2.Children.Add(NewLabel("没有隧道就点「新建一条」；也可以先去官网建好（类型选 TCP）再回来刷新。", False))
            CmbTunnel.Width = 360
            CmbTunnel.Height = 30
            CmbTunnel.HorizontalAlignment = HorizontalAlignment.Left
            P2.Children.Add(CmbTunnel)
            Dim Row2 As New StackPanel With {.Orientation = Orientation.Horizontal, .Margin = New Thickness(0, 10, 0, 0)}
            StyleButton(BtnRefresh, "刷新列表", 100)
            AddHandler BtnRefresh.Click, Sub(s, e) LoadTunnels(True)
            StyleButton(BtnCreate, "新建一条", 100)
            AddHandler BtnCreate.Click, Sub(s, e) CreateTunnelNow()
            Row2.Children.Add(BtnRefresh)
            Row2.Children.Add(BtnCreate)
            P2.Children.Add(Row2)
            Card2.Child = P2
            Pan.Children.Add(Card2)

            '第 3 步：端口与启动
            Dim Card3 = NewCard()
            Dim P3 As New StackPanel()
            P3.Children.Add(NewLabel("第三步 · 开房间并启动", True))
            P3.Children.Add(NewLabel("先在游戏里：单人游戏 → 对局域网开放（记得开作弊才能用命令）。端口一般 25565，启动器也能自动读。", False))
            Dim Row3 As New StackPanel With {.Orientation = Orientation.Horizontal}
            Row3.Children.Add(NewLabel("本机端口", False))
            TxtPort.Width = 90
            TxtPort.Height = 30
            TxtPort.Margin = New Thickness(6, 0, 8, 0)
            Row3.Children.Add(TxtPort)
            StyleButton(BtnDetect, "从游戏日志读取", 140)
            AddHandler BtnDetect.Click, Sub(s, e) DetectPort()
            Row3.Children.Add(BtnDetect)
            P3.Children.Add(Row3)

            Dim Row4 As New StackPanel With {.Orientation = Orientation.Horizontal, .Margin = New Thickness(0, 12, 0, 0)}
            StyleButton(BtnStart, "开始联机", 120)
            AddHandler BtnStart.Click, Sub(s, e) StartLinkNow()
            StyleButton(BtnStop, "停止", 90)
            AddHandler BtnStop.Click, Sub(s, e) StopLinkNow()
            Row4.Children.Add(BtnStart)
            Row4.Children.Add(BtnStop)
            P3.Children.Add(Row4)

            LabStatus.Margin = New Thickness(0, 10, 0, 0)
            LabStatus.TextWrapping = TextWrapping.Wrap
            LabStatus.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            P3.Children.Add(LabStatus)

            LabAddress.FontSize = 18
            LabAddress.FontWeight = FontWeights.Bold
            LabAddress.Margin = New Thickness(0, 6, 0, 0)
            LabAddress.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush2")
            P3.Children.Add(LabAddress)

            Dim Row5 As New StackPanel With {.Orientation = Orientation.Horizontal, .Margin = New Thickness(0, 8, 0, 0)}
            StyleButton(BtnCopy, "复制地址", 100)
            AddHandler BtnCopy.Click, Sub(s, e) CopyAddress()
            Row5.Children.Add(BtnCopy)
            P3.Children.Add(Row5)
            Card3.Child = P3
            Pan.Children.Add(Card3)

            '日志
            Dim Card4 = NewCard()
            Dim P4 As New StackPanel()
            P4.Children.Add(NewLabel("运行日志（出问题时把这里的内容发给我）", True))
            TxtLog.Height = 150
            TxtLog.IsReadOnly = True
            TxtLog.VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            TxtLog.FontFamily = New FontFamily("Consolas, Microsoft YaHei UI")
            TxtLog.FontSize = 11
            TxtLog.TextWrapping = TextWrapping.Wrap
            TxtLog.SetResourceReference(TextBox.BackgroundProperty, "ColorBrush8")
            TxtLog.SetResourceReference(TextBox.ForegroundProperty, "ColorBrushGray2")
            P4.Children.Add(TxtLog)
            Card4.Child = P4
            Pan.Children.Add(Card4)

            Pan.Children.Add(NewLabel("朋友那边怎么进：多人游戏 → 添加服务器 → 粘贴上面的地址 → 加入。如果连不上，先确认你这边「开始联机」还在运行。", False))

            Content = Root
        End Sub

        Private Sub LoadState()
            ClearChildren(TxtToken)
            TxtToken.Text = EasyLink.GetToken()
            TxtPort.Text = EasyLink.GetLocalPort().ToString()
            If EasyLink.GetToken() <> "" Then LoadTunnels(False)
            RefreshStatus()
            Timer.Start()
        End Sub

        Private Sub ClearChildren(Control As Control)
            Control.ClearValue(TextBox.TextProperty)
        End Sub

        Private Sub SaveToken()
            EasyLink.SetToken(TxtToken.Text)
            If EasyLink.GetToken() = "" Then
                LabStatus.Text = "访问密钥是空的。"
                Return
            End If
            LoadTunnels(True)
        End Sub

        Private Sub LoadTunnels(ShowHint As Boolean)
            If EasyLink.GetToken() = "" Then
                LabStatus.Text = "请先填访问密钥。"
                Return
            End If
            LabStatus.Text = "正在读取隧道列表……"
            RunInNewThread(
            Sub()
                Try
                    Dim List_ = EasyLink.ListTunnels()
                    RunInUi(
                    Sub()
                        Tunnels = List_
                        CmbTunnel.Items.Clear()
                        For Each T In Tunnels
                            CmbTunnel.Items.Add(T)
                        Next
                        Dim Saved = EasyLink.GetTunnelId()
                        Dim Found As Integer = -1
                        For i = 0 To Tunnels.Count - 1
                            If Tunnels(i).Id = Saved Then Found = i
                        Next
                        If Found >= 0 Then
                            CmbTunnel.SelectedIndex = Found
                        ElseIf Tunnels.Count > 0 Then
                            CmbTunnel.SelectedIndex = 0
                            EasyLink.SetTunnelId(Tunnels(0).Id)
                        End If
                        LabStatus.Text = If(Tunnels.Count = 0, "这个账号下还没有隧道，点「新建一条」或去官网建一条 TCP 隧道。", "读取到 " & Tunnels.Count & " 条隧道。")
                        If ShowHint AndAlso Tunnels.Count > 0 Then Hint("隧道列表已更新")
                    End Sub)
                Catch ex As Exception
                    RunInUi(Sub() LabStatus.Text = "读取隧道失败：" & ex.Message)
                End Try
            End Sub, "EasyLink LoadTunnels")
        End Sub

        Private Function ShowFriendlyError(Msg As String) As Boolean
            If Msg.Contains("实名") Then
                Dim R = MyMsgBox(
                    "这个樱花账号还没完成实名认证，所以现在建不了隧道。" & vbCrLf & vbCrLf &
                    "实名认证是樱花穿透的要求，在官网上免费做，大约 3 分钟：" & vbCrLf &
                    "1. 点下面的「去实名认证」打开官网" & vbCrLf &
                    "2. 右上角头像 → 用户信息 → 实名认证" & vbCrLf &
                    "3. 按提示完成人脸认证后，回到这里再点一次「新建一条」",
                    "需要先实名认证", "去实名认证", "知道了")
                If R = 1 Then Process.Start("https://www.natfrp.com/user/profile")
                Return True
            End If
            If Msg.Contains("访问密钥") OrElse Msg.Contains("401") Then
                Dim R = MyMsgBox(
                    "访问密钥不对或已经失效。" & vbCrLf & vbCrLf &
                    "请到官网「用户信息」页重新复制访问密钥，粘贴到第一步的输入框，再点「保存并读取隧道」。",
                    "访问密钥不对", "打开官网", "知道了")
                If R = 1 Then Process.Start("https://www.natfrp.com/user/profile")
                Return True
            End If
            Return False
        End Function

        Private Sub CreateTunnelNow()
            If EasyLink.GetToken() = "" Then
                LabStatus.Text = "请先填访问密钥。"
                Return
            End If
            Dim Port As Integer
            If Not Integer.TryParse(TxtPort.Text, Port) Then Port = EasyLink.GetLocalPort()
            If MyMsgBox("现在按当前本地端口（" & Port & "）新建一条 TCP 隧道，名称用「PCLEasy_" & Port & "」。", "新建联机隧道", "新建", "取消") <> 1 Then Return
            LabStatus.Text = "正在新建隧道……"
            RunInNewThread(
            Sub()
                Dim T = EasyLink.EnsureTunnel("PCLEasy_" & Port, Port)
                RunInUi(
                Sub()
                    If T Is Nothing Then
                        Dim Msg = EasyLink.LastError
                        If ShowFriendlyError(Msg) Then
                            LabStatus.Text = "新建失败：需要先处理上面弹窗里的问题。"
                        Else
                            LabStatus.Text = "新建失败：" & Msg
                        End If
                    Else
                        EasyLink.SetTunnelId(T.Id)
                        Hint("隧道已创建")
                        LoadTunnels(False)
                    End If
                End Sub)
            End Sub, "EasyLink CreateTunnel")
        End Sub

        Private Sub DetectPort()
            Dim P = EasyLink.GuessLanPort()
            If P = 0 Then
                LabStatus.Text = "没读到端口。请在游戏里先「对局域网开放」，或手动填端口（常见 25565）。"
            Else
                TxtPort.Text = P.ToString()
                EasyLink.SetLocalPort(P)
                LabStatus.Text = "已从游戏日志读到端口：" & P
            End If
        End Sub

        Private Sub StartLinkNow()
            Dim Tunnel = TryCast(CmbTunnel.SelectedItem, EasyLink.TunnelInfo)
            If Tunnel Is Nothing Then
                LabStatus.Text = "请先选一条隧道。"
                Return
            End If
            Dim Port As Integer
            If Not Integer.TryParse(TxtPort.Text, Port) OrElse Port < 1 OrElse Port > 65535 Then
                LabStatus.Text = "端口要填 1 到 65535 之间的数字。"
                Return
            End If
            EasyLink.SetTunnelId(Tunnel.Id)
            LabStatus.Text = "正在启动联机……（第一次会先下载组件，约 10 MB）"
            RunInNewThread(
            Sub()
                Dim Ok = EasyLink.StartLink(Tunnel.Id, Port)
                RunInUi(
                Sub()
                    If Not Ok Then
                        If ShowFriendlyError(EasyLink.LastError) Then
                            LabStatus.Text = "启动失败：需要先处理上面弹窗里的问题。"
                        Else
                            LabStatus.Text = "启动失败：" & EasyLink.LastError
                        End If
                    Else
                        LabStatus.Text = "正在连接樱花穿透节点……连上后这里会显示地址。"
                        BtnStart.IsEnabled = False
                        BtnStop.IsEnabled = True
                    End If
                End Sub)
            End Sub, "EasyLink Start")
        End Sub

        Private Sub StopLinkNow()
            EasyLink.StopLink()
            LabStatus.Text = "已停止联机。"
            LabAddress.Text = ""
            BtnStart.IsEnabled = True
            BtnStop.IsEnabled = False
        End Sub

        Private Sub CopyAddress()
            If LabAddress.Text = "" Then Return
            Clipboard.SetText(LabAddress.Text)
            Hint("公网地址已复制，发给朋友就能进")
        End Sub

        Private Sub RefreshStatus()
            If EasyLink.FrpcRunning Then
                BtnStart.IsEnabled = False
                BtnStop.IsEnabled = True
                If EasyLink.LastAddress <> "" Then
                    LabAddress.Text = EasyLink.LastAddress
                Else
                    LabAddress.Text = "（正在获取公网地址……）"
                End If
            Else
                BtnStart.IsEnabled = True
                BtnStop.IsEnabled = False
            End If
        End Sub

        Private Sub RefreshLog()
            TxtLog.Text = EasyLink.GetFrpcLog()
            If TxtLog.Text <> "" Then TxtLog.ScrollToEnd()
        End Sub

    End Class

End Namespace
