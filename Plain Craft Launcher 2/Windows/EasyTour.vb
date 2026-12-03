Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Threading
Imports System.Windows.Input

''' <summary>
''' 新手教程：一步步把启动器的主要页面和常用功能讲一遍。
''' </summary>
Namespace Windows

Public Class EasyTour
    Inherits Window

    Private Class StepInfo
        Public Title As String
        Public Body As String
        Public Nav As Action
    End Class

    Private Shared Current As EasyTour
    Private Steps As New List(Of StepInfo)
    Private Index As Integer = 0
    Private LabCounter As TextBlock
    Private LabTitle As TextBlock
    Private LabBody As TextBlock
    Private BtnPrev As Button
    Private BtnNext As Button

    Public Shared Sub StartTour()
        RunInUi(
            Sub()
                If FrmMain Is Nothing Then Return
                If Current IsNot Nothing Then
                    Current.Close()
                    Current = Nothing
                End If
                Current = New EasyTour()
                Current.Owner = FrmMain
                Current.Show()
            End Sub)
    End Sub

    Public Sub New()
        Title = "新手教程"
        Width = 480
        Height = 300
        WindowStyle = WindowStyle.ToolWindow
        ResizeMode = ResizeMode.NoResize
        ShowInTaskbar = False
        Topmost = True
        Background = New SolidColorBrush(Color.FromRgb(&HF7, &HF9, &HFC))
        FontFamily = New FontFamily("Microsoft YaHei UI")

        BuildSteps()
        BuildUi()

        AddHandler Loaded,
            Sub()
                Dim LeftTarget As Double = If(FrmMain IsNot Nothing, FrmMain.Left + FrmMain.ActualWidth - ActualWidth - 28, 200)
                Dim TopTarget As Double = If(FrmMain IsNot Nothing, FrmMain.Top + FrmMain.ActualHeight - ActualHeight - 56, 200)
                Dim Work = SystemParameters.WorkArea
                Me.Left = Math.Max(Work.Left + 8, Math.Min(LeftTarget, Work.Right - ActualWidth - 8))
                Me.Top = Math.Max(Work.Top + 8, Math.Min(TopTarget, Work.Bottom - ActualHeight - 8))
                ShowStep(0)
            End Sub
    End Sub

    Private Sub BuildSteps()
        Steps.Add(New StepInfo With {.Title = "欢迎！先认识一下启动器",
            .Body = "启动器本身不包含游戏，它的作用是：帮你把游戏下载下来、装模组和光影、然后启动游戏。" & vbCrLf & vbCrLf &
                    "接下来 9 步，我带你把这个界面走一遍，每一步只讲一件事。随时可以点右下角「跳过教程」。",
            .Nav = Nothing})

        Steps.Add(New StepInfo With {.Title = "启动页：平时玩就点这里",
            .Body = "中间最大的按钮就是进游戏。" & vbCrLf &
                    "· 按钮上写着当前选中的版本（比如 1.21.11-Fabric）。" & vbCrLf &
                    "· 下面「版本选择」可以换版本、新建版本。" & vbCrLf &
                    "· 「版本设置」能改内存、Java、快捷设置（亮度、渲染距离）。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Launch)})

        Steps.Add(New StepInfo With {.Title = "下载 → 一键安装：装游戏的入口",
            .Body = "第一次用，就来这里装游戏：" & vbCrLf &
                    "· 先选「玩原版」还是「加模组」。" & vbCrLf &
                    "· 加模组的话，再选 Fabric（推荐）或 Forge。" & vbCrLf &
                    "· 点「开始安装」，等下载完，再点上面的「启动游戏」就能玩。" & vbCrLf &
                    "装完还会问你要不要顺手装优化 Mod 和光影，可以点「先不装」。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadEasy)})

        Steps.Add(New StepInfo With {.Title = "下载 → 社区资源：找 Mod 和整合包",
            .Body = "想加 Mod、找整合包、换光影，都在左边这几项里。" & vbCrLf &
                    "· 搜索后点结果进详情页，再点某个版本 —— 就直接装进当前版本，前置依赖也会一起装。" & vbCrLf &
                    "· 点条目右边的小图标是「另存为」，只下载不安装。" & vbCrLf &
                    "装之前会检查冲突和版本对不对得上。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Download, FormMain.PageSubType.DownloadMod)})

        Steps.Add(New StepInfo With {.Title = "设置 → 启动：内存和 Java",
            .Body = "这里管「游戏能分到多少内存」和「用哪个 Java」。" & vbCrLf &
                    "· 内存保持「自动配置」就好，启动器会按电脑情况分配。" & vbCrLf &
                    "· Java 一般也不用管，启动器会自动找；找不到时会提示你下载。" & vbCrLf &
                    "装整合包卡顿时，再回来把内存调大一点。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)})

        Steps.Add(New StepInfo With {.Title = "设置 → 个性化：换个样子",
            .Body = "这里能改界面风格：" & vbCrLf &
                    "· 默认：原来的样子。" & vbCrLf &
                    "· Windows 11：浅色、方角、毛玻璃背景。" & vbCrLf &
                    "· iOS 玻璃：半透明卡片、大圆角。" & vbCrLf &
                    "下面还能换背景图片和背景音乐。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupUI)})

        Steps.Add(New StepInfo With {.Title = "设置 → 其他：百宝箱",
            .Body = "遇到问题时，这些工具最有用：" & vbCrLf &
                    "· 打开游戏文件夹 / 备份存档到桌面 / 清理日志" & vbCrLf &
                    "· 导出诊断包：出问题时打包日志，发给别人帮忙看" & vbCrLf &
                    "· 清理内存、AI 答疑（离线小模型）、指令工坊（Ctrl+Alt+K 呼出）",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupSystem)})

        Steps.Add(New StepInfo With {.Title = "报错了怎么办",
            .Body = "看到红色报错框别慌，按这个顺序来：" & vbCrLf &
                    "1. 先点弹窗里的「复制文字」，把报错整段复制下来。" & vbCrLf &
                    "2. 打开百宝箱的「AI 答疑」，把报错粘进去问一下（常见报错有内置答案）。" & vbCrLf &
                    "3. 还不行，就「导出诊断包」，把压缩包发给懂行的朋友。" & vbCrLf &
                    "4. 最后再考虑删掉这个版本重装 —— 存档在 saves 里，记得先备份。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupSystem)})

        Steps.Add(New StepInfo With {.Title = "就这些，去玩吧",
            .Body = "记住三件事就够了：" & vbCrLf &
                    "· 装游戏去「下载 → 一键安装」。" & vbCrLf &
                    "· 平时点「启动」页的大按钮。" & vbCrLf &
                    "· 出问题先「复制文字」，再「AI 答疑」或「导出诊断包」。" & vbCrLf & vbCrLf &
                    "想再看一遍：设置 → 其他 → 百宝箱 →「新手教程」。",
            .Nav = Sub() FrmMain.PageChange(FormMain.PageType.Launch)})
    End Sub

    Private Sub BuildUi()
        Dim Root As New Grid()
        Root.Margin = New Thickness(20, 14, 20, 14)
        Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Root.RowDefinitions.Add(New RowDefinition With {.Height = New GridLength(1, GridUnitType.Star)})
        Root.RowDefinitions.Add(New RowDefinition With {.Height = GridLength.Auto})
        Content = Root

        Dim Header As New StackPanel With {.Orientation = Orientation.Horizontal}
        LabCounter = New TextBlock With {.Text = "第 1 步", .FontSize = 12, .Foreground = New SolidColorBrush(Color.FromRgb(&H6B, &H73, &H80)), .VerticalAlignment = VerticalAlignment.Center}
        Header.Children.Add(LabCounter)
        Root.Children.Add(Header)
        Grid.SetRow(Header, 0)

        LabTitle = New TextBlock With {.FontSize = 17, .FontWeight = FontWeights.Bold, .Margin = New Thickness(0, 6, 0, 8), .TextWrapping = TextWrapping.Wrap}
        LabTitle.Foreground = New SolidColorBrush(Color.FromRgb(&H1F, &H23, &H29))
        Root.Children.Add(LabTitle)
        Grid.SetRow(LabTitle, 1)

        LabBody = New TextBlock With {.FontSize = 13, .TextWrapping = TextWrapping.Wrap, .LineHeight = 21}
        LabBody.Foreground = New SolidColorBrush(Color.FromRgb(&H3A, &H40, &H48))
        Dim Scroll As New ScrollViewer With {.VerticalScrollBarVisibility = ScrollBarVisibility.Auto, .Content = LabBody}
        Root.Children.Add(Scroll)
        Grid.SetRow(Scroll, 2)

        Dim Buttons As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right, .Margin = New Thickness(0, 10, 0, 0)}
        BtnPrev = MakeButton("上一步", False)
        AddHandler BtnPrev.Click, Sub() ShowStep(Index - 1)
        Dim Skip As Button = MakeButton("跳过教程", False)
        AddHandler Skip.Click, Sub() Close()
        BtnNext = MakeButton("下一步", True)
        AddHandler BtnNext.Click, Sub() ShowStep(Index + 1)
        Buttons.Children.Add(BtnPrev)
        Buttons.Children.Add(Skip)
        Buttons.Children.Add(BtnNext)
        Root.Children.Add(Buttons)
        Grid.SetRow(Buttons, 3)
    End Sub

    Private Function MakeButton(Text As String, Primary As Boolean) As Button
        Dim B As New Button With {.Content = Text, .Padding = New Thickness(14, 5, 14, 5), .Margin = New Thickness(8, 0, 0, 0), .FontSize = 13, .Cursor = Cursors.Hand}
        If Primary Then
            B.Background = New SolidColorBrush(Color.FromRgb(&H1E, &H6F, &HFF))
            B.Foreground = Brushes.White
            B.BorderThickness = New Thickness(0)
        Else
            B.Background = Brushes.White
            B.Foreground = New SolidColorBrush(Color.FromRgb(&H33, &H3A, &H44))
            B.BorderBrush = New SolidColorBrush(Color.FromRgb(&HD5, &HDB, &HE3))
        End If
        Return B
    End Function

    Private Sub ShowStep(NewIndex As Integer)
        If NewIndex < 0 Then NewIndex = 0
        If NewIndex >= Steps.Count Then
            Close()
            Return
        End If
        Index = NewIndex
        Dim S = Steps(Index)
        LabCounter.Text = $"第 {Index + 1} / {Steps.Count} 步"
        LabTitle.Text = S.Title
        LabBody.Text = S.Body
        BtnPrev.IsEnabled = Index > 0
        BtnNext.Content = If(Index = Steps.Count - 1, "完成", "下一步")
        Try
            If S.Nav IsNot Nothing Then RunInUi(S.Nav)
        Catch ex As Exception
            Logger.Warn(ex, "新手教程切换页面失败")
        End Try
    End Sub

    Protected Overrides Sub OnClosed(e As EventArgs)
        MyBase.OnClosed(e)
        If Current Is Me Then Current = Nothing
    End Sub
End Class

End Namespace
