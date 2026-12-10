Imports System.IO
Public Class PageInstanceSetup

    Private LoadedFirst As Boolean = False
    Private ReadOnly PresetTargets As New List(Of String)
    Private Sub PageSetupSystem_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重复加载部分
        PanBack.ScrollToHome()
        RefreshRam(False)

        '由于各个版本不同，每次都需要重新加载
        AniControlEnabled += 1
        Reload()
        AniControlEnabled -= 1

        '非重复加载部分
        If LoadedFirst Then Return
        LoadedFirst = True
        AddHandler ComboPresetTarget.DropDownOpened, AddressOf ComboPresetTarget_DropDownOpened

        'Java 加载器同步
        AddHandler PageInstanceLeft.CurrentJavaWorker.Started, AddressOf UpdateJavaRelatedUi
        AddHandler PageInstanceLeft.CurrentJavaWorker.Stopped, AddressOf UpdateJavaRelatedUi

        '版本范围校验
        TextArgumentJavaRange.ValidateRules = New ObjectModel.Collection(Of Validate) From {New ValidateFunc(
        Function(Str As String)
            Try
                If String.IsNullOrWhiteSpace(Str) Then Return "不能为空"
                Dim Range = ValueRange(Of Version).FromString(Str, Function(s) StringUtils.ParseVersionWithDefaults(s))
                If Range.IsEmpty Then Return "范围下限的版本号比上限更高，导致该范围无法匹配到任何版本"
                If Range.HasLower AndAlso Range.Lower.Major <= 1 AndAlso (Range.Lower.Minor > 0 OrElse Range.Lower.Build > 0 OrElse Range.Lower.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 1 AndAlso (Range.Upper.Minor > 0 OrElse Range.Upper.Build > 0 OrElse Range.Upper.Revision > 0) Then Return "不应使用 1.x 格式进行匹配（例如，若想匹配 Java 17，应填写 17 而非 1.17）"
                If Range.HasUpper AndAlso Range.Upper.Major <= 4 Then Return "该范围所要求的 Java 版本过低"
                If Range.HasUpper AndAlso Range.IsUpperInclusive AndAlso Range.Upper.Minor <= 0 AndAlso Range.Upper.Build <= 0 Then Return $"右侧闭区间的意图并不明确。如果不想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major}){vbRQ}。如果想允许 Java {Range.Upper.Major}，请改为 {vbLQ}{Range.Upper.Major + 1}){vbRQ}。"
                If Range.Intersect(ValueRange(Of Version).OpenClosed(New Version(5, 0), New Version(99, 0))).IsEmpty() Then Return "该范围无法匹配到任何常见的 Java"
                Return ""
            Catch ex As Exception
                Return ex.Message
            End Try
        End Function)}

        '内存自动刷新
        Dim timer As New Threading.DispatcherTimer With {.Interval = New TimeSpan(0, 0, 0, 1)}
        AddHandler timer.Tick, AddressOf RefreshRam
        timer.Start()

    End Sub
    Public Sub Reload()
        Try
            RefreshPresetUi()

            '启动参数
            RefreshL10nUi()
            Dim _unused = PageInstanceLeft.Instance.PathIndie '触发自动判定
            ComboArgumentIndieV2.SelectedIndex = If(Settings.Get(Of Boolean)("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance), 0, 1)
            UpdateJavaList()

            '服务器
            ComboServerLogin.SelectedIndex = Settings.Get(Of Integer)("VersionServerLogin", Instance:=PageInstanceLeft.Instance)
            ComboServerLoginLast = ComboServerLogin.SelectedIndex
            UpdateServerLoginUI()

            '高级设置
            If Settings.Get(Of Integer)("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance) = 2 Then
                Logger.Info("已迁移老版本的关闭文件校验设置")
                Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
                Settings.Set("VersionAdvanceAssetsV2", True, Instance:=PageInstanceLeft.Instance)
            End If

            SettingService.RefreshSettings(Me)

            '游戏内存
            OnVersionRamTypeChanged(Settings.Get(Of Integer)("VersionRamType", Instance:=PageInstanceLeft.Instance))

            '快捷设置（options.txt）
            LoadQuickOptions()

        Catch ex As Exception
            Logger.Error(ex, "重载版本独立设置时出错")
        End Try
    End Sub

    '初始化
    Public Sub Reset()
        Try

            SettingService.ResetSettings(Me)

            Settings.Reset("VersionServerLogin", Instance:=PageInstanceLeft.Instance)
            Settings.Reset("VersionArgumentIndieV2", Instance:=PageInstanceLeft.Instance)
            Settings.Reset("VersionAdvanceAssets", Instance:=PageInstanceLeft.Instance)
            Configs.JavaForced.Reset(PageInstanceLeft.Instance.Config)
            JavaListRefreshWorker.Start()

            Logger.Info("已初始化版本独立设置")
            Hint("已初始化版本独立设置！", HintType.Green, False)
        Catch ex As Exception
            Logger.Error(ex, "初始化版本独立设置失败", LogBehavior.Alert)
        End Try

        Reload()
    End Sub

#Region "快捷设置（游戏内 options.txt）"

    Private IsLoadingQuick As Boolean = False

    Private ReadOnly Property QuickOptionsFile As String
        Get
            Return PageInstanceLeft.Instance.PathIndie & "options.txt"
        End Get
    End Property

    ' 读取 options.txt 里常见的游戏内选项，刷新到界面上。
    Private Sub LoadQuickOptions()
        If PageInstanceLeft.Instance Is Nothing OrElse SliderGamma Is Nothing Then Return
        IsLoadingQuick = True
        Try
            Dim Gamma As Double = Val(ReadIni(QuickOptionsFile, "gamma", "0.5"))
            SliderGamma.Value = CInt(Math.Round(Gamma * 100))
            LabGammaValue.Text = SliderGamma.Value & "%"

            Dim Render As Integer = CInt(Val(ReadIni(QuickOptionsFile, "renderDistance", "12")))
            SliderRenderDistance.Value = Math.Max(0, Math.Min(30, Render - 2))
            LabRenderValue.Text = (SliderRenderDistance.Value + 2) & " 区块"

            Select Case Val(ReadIni(QuickOptionsFile, "maxFps", "260"))
                Case Is <= 60 : ComboMaxFps.SelectedIndex = 0
                Case Is <= 120 : ComboMaxFps.SelectedIndex = 1
                Case Is <= 144 : ComboMaxFps.SelectedIndex = 2
                Case Is <= 240 : ComboMaxFps.SelectedIndex = 3
                Case Else : ComboMaxFps.SelectedIndex = 4
            End Select

            Select Case ReadIni(QuickOptionsFile, "particles", "all").Lower
                Case "minimal" : ComboParticles.SelectedIndex = 2
                Case "decreased" : ComboParticles.SelectedIndex = 1
                Case Else : ComboParticles.SelectedIndex = 0
            End Select

            ComboGuiScale.SelectedIndex = Math.Max(0, Math.Min(4, CInt(Val(ReadIni(QuickOptionsFile, "guiScale", "0")))))

            Dim Sensitivity As Double = Val(ReadIni(QuickOptionsFile, "sensitivity", "0.5"))
            SliderSensitivity.Value = CInt(Math.Round(Sensitivity * 100))
            LabSensitivityValue.Text = SliderSensitivity.Value & "%"

            Dim Fov As Integer = CInt(Val(ReadIni(QuickOptionsFile, "fov", "70")))
            SliderFov.Value = Math.Max(0, Math.Min(80, Fov - 30))
            LabFovValue.Text = (SliderFov.Value + 30) & "°"

            CheckBobView.Checked = ReadIni(QuickOptionsFile, "bobView", "true").Lower <> "false"
            CheckAutoJump.Checked = ReadIni(QuickOptionsFile, "autoJump", "false").Lower = "true"

            Select Case ReadIni(QuickOptionsFile, "graphics", "fancy").Lower
                Case "fast" : ComboGraphics.SelectedIndex = 0
                Case "fabulous" : ComboGraphics.SelectedIndex = 2
                Case Else : ComboGraphics.SelectedIndex = 1
            End Select
        Catch ex As Exception
            Logger.Error(ex, "读取游戏内选项失败")
        Finally
            IsLoadingQuick = False
        End Try
    End Sub

    Private Sub WriteQuickOption(Key As String, Value As String)
        If PageInstanceLeft.Instance Is Nothing Then Return
        Try
            WriteIni(QuickOptionsFile, Key, Value)
            IniClearCache(QuickOptionsFile)
            LabQuickStatus.Text = "已保存，下次启动游戏生效"
        Catch ex As Exception
            Logger.Error(ex, "写入游戏内选项失败", LogBehavior.Toast)
            LabQuickStatus.Text = "保存失败，请查看日志"
        End Try
    End Sub

    Private Sub SliderGamma_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        LabGammaValue.Text = SliderGamma.Value & "%"
        WriteQuickOption("gamma", (SliderGamma.Value / 100).ToString("0.00", Globalization.CultureInfo.InvariantCulture))
    End Sub

    Private Sub BtnGammaMax_Click(sender As Object, e As MouseButtonEventArgs)
        SliderGamma.Value = 100
    End Sub

    Private Sub SliderRenderDistance_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        LabRenderValue.Text = (SliderRenderDistance.Value + 2) & " 区块"
        WriteQuickOption("renderDistance", (SliderRenderDistance.Value + 2).ToString())
    End Sub

    Private Sub ComboMaxFps_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If IsLoadingQuick Then Return
        Select Case ComboMaxFps.SelectedIndex
            Case 0 : WriteQuickOption("maxFps", "60")
            Case 1 : WriteQuickOption("maxFps", "120")
            Case 2 : WriteQuickOption("maxFps", "144")
            Case 3 : WriteQuickOption("maxFps", "240")
            Case Else : WriteQuickOption("maxFps", "260")
        End Select
    End Sub

    Private Sub ComboParticles_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If IsLoadingQuick Then Return
        Select Case ComboParticles.SelectedIndex
            Case 1 : WriteQuickOption("particles", "decreased")
            Case 2 : WriteQuickOption("particles", "minimal")
            Case Else : WriteQuickOption("particles", "all")
        End Select
    End Sub

    Private Sub ComboGuiScale_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If IsLoadingQuick Then Return
        WriteQuickOption("guiScale", Math.Max(0, ComboGuiScale.SelectedIndex).ToString())
    End Sub

    Private Sub SliderSensitivity_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        LabSensitivityValue.Text = SliderSensitivity.Value & "%"
        WriteQuickOption("sensitivity", (SliderSensitivity.Value / 100).ToString("0.00", Globalization.CultureInfo.InvariantCulture))
    End Sub

    Private Sub SliderFov_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        LabFovValue.Text = (SliderFov.Value + 30) & "°"
        WriteQuickOption("fov", (SliderFov.Value + 30).ToString())
    End Sub

    Private Sub CheckBobView_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        WriteQuickOption("bobView", If(CheckBobView.Checked, "true", "false"))
    End Sub

    Private Sub CheckAutoJump_Change(sender As Object, user As Boolean)
        If IsLoadingQuick Then Return
        WriteQuickOption("autoJump", If(CheckAutoJump.Checked, "true", "false"))
    End Sub

    Private Sub ComboGraphics_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If IsLoadingQuick Then Return
        Select Case ComboGraphics.SelectedIndex
            Case 0 : WriteQuickOption("graphics", "fast")
            Case 2 : WriteQuickOption("graphics", "fabulous")
            Case Else : WriteQuickOption("graphics", "fancy")
        End Select
    End Sub

    Private Sub BtnQuickReset_Click(sender As Object, e As MouseButtonEventArgs)
        IsLoadingQuick = True
        Try
            WriteIni(QuickOptionsFile, "gamma", "0.50")
            WriteIni(QuickOptionsFile, "renderDistance", "12")
            WriteIni(QuickOptionsFile, "maxFps", "260")
            WriteIni(QuickOptionsFile, "particles", "all")
            WriteIni(QuickOptionsFile, "guiScale", "0")
            WriteIni(QuickOptionsFile, "sensitivity", "0.50")
            WriteIni(QuickOptionsFile, "fov", "70")
            WriteIni(QuickOptionsFile, "bobView", "true")
            WriteIni(QuickOptionsFile, "autoJump", "false")
            WriteIni(QuickOptionsFile, "graphics", "fancy")
            IniClearCache(QuickOptionsFile)
        Finally
            IsLoadingQuick = False
        End Try
        LoadQuickOptions()
        LabQuickStatus.Text = "已恢复默认值，下次启动游戏生效"
    End Sub

#End Region

#Region "游戏内存"

    Public Shared Sub OnVersionRamTypeChanged(Type As Integer)
        If FrmInstanceSetup Is Nothing Then Return
        FrmInstanceSetup.RamType(Type)
    End Sub

    Public Sub RamType(Type As Integer)
        If SliderRamCustom Is Nothing Then Return
        SliderRamCustom.IsEnabled = (Type = 1)
    End Sub

    ''' <summary>
    ''' 刷新 UI 上的 RAM 显示。
    ''' </summary>
    Public Sub RefreshRam(ShowAnim As Boolean)
        If LabRamGame Is Nothing OrElse LabRamUsed Is Nothing OrElse FrmMain.PageCurrent <> FormMain.PageType.InstanceSetup OrElse FrmInstanceLeft.PageID <> FormMain.PageSubType.InstanceSetup Then Return
        '获取内存情况
        Dim RamGame As Double = Math.Round(GetRam(PageInstanceLeft.Instance), 5)
        Dim RamTotal As Double = Math.Round(My.Computer.Info.TotalPhysicalMemory / 1024 / 1024 / 1024, 1)
        Dim RamAvailable As Double = Math.Round(My.Computer.Info.AvailablePhysicalMemory / 1024 / 1024 / 1024, 1)
        Dim RamGameActual As Double = Math.Round(Math.Min(RamGame, RamAvailable), 5)
        Dim RamUsed As Double = Math.Round(RamTotal - RamAvailable, 5)
        Dim RamEmpty As Double = Math.Round((RamTotal - RamUsed - RamGame).Clamp(0, 1000), 1)
        '设置最大可用内存
        If RamTotal <= 1.5 Then
            SliderRamCustom.MaxValue = Math.Max(Math.Floor((RamTotal - 0.3) / 0.1), 1)
        ElseIf RamTotal <= 8 Then
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 1.5) / 0.5) + 12
        ElseIf RamTotal <= 16 Then
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 8) / 1) + 25
        Else
            SliderRamCustom.MaxValue = Math.Floor((RamTotal - 16) / 2) + 33
        End If
        '设置文本
        LabRamGame.Text = If(RamGame = Math.Floor(RamGame), RamGame & ".0", RamGame) & " GB" &
                          If(RamGame <> RamGameActual, " (可用 " & If(RamGameActual = Math.Floor(RamGameActual), RamGameActual & ".0", RamGameActual) & " GB)", "")
        LabRamUsed.Text = If(RamUsed = Math.Floor(RamUsed), RamUsed & ".0", RamUsed) & " GB"
        LabRamTotal.Text = " / " & If(RamTotal = Math.Floor(RamTotal), RamTotal & ".0", RamTotal) & " GB"
        If ShowAnim Then
            '宽度动画
            AniStart({
                AaGridLengthWidth(ColumnRamUsed, RamUsed - ColumnRamUsed.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                AaGridLengthWidth(ColumnRamGame, RamGameActual - ColumnRamGame.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong)),
                AaGridLengthWidth(ColumnRamEmpty, RamEmpty - ColumnRamEmpty.Width.Value, 800,, New AniEaseOutFluent(AniEasePower.Strong))
            }, "VersionSetup Ram Grid")
        Else
            '宽度设置
            ColumnRamUsed.Width = New GridLength(RamUsed, GridUnitType.Star)
            ColumnRamGame.Width = New GridLength(RamGameActual, GridUnitType.Star)
            ColumnRamEmpty.Width = New GridLength(RamEmpty, GridUnitType.Star)
        End If
    End Sub
    Private Sub RefreshRam() Handles SliderRamCustom.Change, RadioRamType0.Check, RadioRamType1.Check, RadioRamType2.Check
        RefreshRam(True)
    End Sub

    Private RamTextLeft As Integer = 2, RamTextRight As Integer = 1
    ''' <summary>
    ''' 刷新 UI 上的文本位置。
    ''' </summary>
    Private Sub RefreshRamText() Handles RectRamGame.SizeChanged, RectRamEmpty.SizeChanged, LabRamGame.SizeChanged
        '获取宽度信息
        Dim RectUsedWidth = RectRamUsed.ActualWidth
        Dim TotalWidth = PanRamDisplay.ActualWidth
        Dim LabGameWidth = LabRamGame.ActualWidth, LabUsedWidth = LabRamUsed.ActualWidth, LabTotalWidth = LabRamTotal.ActualWidth
        Dim LabGameTitleWidth = LabRamGameTitle.ActualWidth, LabUsedTitleWidth = LabRamUsedTitle.ActualWidth
        '左侧
        Dim Left As Integer
        If RectUsedWidth - 30 < LabUsedWidth OrElse RectUsedWidth - 30 < LabUsedTitleWidth Then
            '全写不下了
            Left = 0
        ElseIf RectUsedWidth - 25 < (LabUsedWidth + LabTotalWidth) Then
            '显示不下完整数据
            Left = 1
        Else
            '正常
            Left = 2
        End If
        If RamTextLeft <> Left Then
            RamTextLeft = Left
            Select Case Left
                Case 0
                    AniStart({
                            AaOpacity(LabRamUsed, -LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, -LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
                Case 1
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, -LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
                Case 2
                    AniStart({
                            AaOpacity(LabRamUsed, 1 - LabRamUsed.Opacity, 100),
                            AaOpacity(LabRamTotal, 1 - LabRamTotal.Opacity, 100),
                            AaOpacity(LabRamUsedTitle, 0.7 - LabRamUsedTitle.Opacity, 100)
                        }, "VersionSetup Ram TextLeft")
            End Select
        End If
        '右侧
        Dim Right As Integer
        If TotalWidth < LabGameWidth + 2 + RectUsedWidth OrElse TotalWidth < LabGameTitleWidth + 2 + RectUsedWidth Then
            '挤到最右边
            Right = 0
        Else
            '正常情况
            Right = 1
        End If
        If Right = 0 Then
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, TotalWidth - LabGameWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, TotalWidth - LabGameTitleWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(TotalWidth - LabGameWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(TotalWidth - LabGameTitleWidth, 0, 0, 5)
            End If
        Else
            If AniControlEnabled = 0 AndAlso (RamTextRight <> Right OrElse AniIsRun("VersionSetup Ram TextRight")) Then
                '需要动画
                AniStart({
                        AaX(LabRamGame, 2 + RectUsedWidth - LabRamGame.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak)),
                        AaX(LabRamGameTitle, 2 + RectUsedWidth - LabRamGameTitle.Margin.Left, 100,, New AniEaseOutFluent(AniEasePower.Weak))
                }, "VersionSetup Ram TextRight")
            Else
                '不需要动画
                LabRamGame.Margin = New Thickness(2 + RectUsedWidth, 3, 0, 0)
                LabRamGameTitle.Margin = New Thickness(2 + RectUsedWidth, 0, 0, 5)
            End If
        End If
        RamTextRight = Right
    End Sub

    ''' <summary>
    ''' 获取当前设置的 RAM 值。单位为 GB。
    ''' </summary>
    Public Shared Function GetRam(Instance As McInstance) As Double
        '跟随全局设置
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 2 Then
            Return PageSetupLaunch.GetRam(Instance, True)
        End If

        '------------------------------------------
        ' 修改下方代码时需要一并修改 PageSetupLaunch
        '------------------------------------------

        '使用当前版本的设置
        Dim RamGive As Double
        If Settings.Get(Of Integer)("VersionRamType", Instance:=Instance) = 0 Then
            '自动配置
            Dim RamAvailable As Double = Math.Round(My.Computer.Info.AvailablePhysicalMemory / 1024 / 1024 / 1024 * 10) / 10
            '确定需求的内存值
            Dim RamMininum As Double '无论如何也需要保证的最低限度内存
            Dim RamTarget1 As Double '估计能勉强带动了的内存
            Dim RamTarget2 As Double '估计没啥问题了的内存
            Dim RamTarget3 As Double '安装过多附加组件需要的内存
            If Instance IsNot Nothing AndAlso Not Instance.IsLoaded Then Instance.Load()
            If Instance IsNot Nothing AndAlso Instance.Modable Then
                '可安装 Mod 的版本
                Dim ModDir = DirectoryUtils.GetInfo(Instance.PathIndie & "mods\")
                Dim ModCount As Integer = If(ModDir.Exists, ModDir.GetFiles.Count(Function(f) {".jar", ".zip", ".litemod"}.Contains(f.Extension.Lower)), 0)
                RamMininum = 0.5 + ModCount / 150
                RamTarget1 = 1.5 + ModCount / 90
                RamTarget2 = 2.7 + ModCount / 50
                RamTarget3 = 4.5 + ModCount / 25
            ElseIf Instance IsNot Nothing AndAlso Instance.Version.HasOptiFine Then
                'OptiFine 版本
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 3
                RamTarget3 = 5
            Else
                '普通版本
                RamMininum = 0.5
                RamTarget1 = 1.5
                RamTarget2 = 2.5
                RamTarget3 = 4
            End If
            Dim RamDelta As Double
            '预分配内存，阶段一，0 ~ T1，100%
            RamDelta = RamTarget1
            RamGive += Math.Min(RamAvailable, RamDelta)
            RamAvailable -= RamDelta
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段二，T1 ~ T2，70%
            RamDelta = RamTarget2 - RamTarget1
            RamGive += Math.Min(RamAvailable * 0.7, RamDelta)
            RamAvailable -= RamDelta / 0.7
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段三，T2 ~ T3，40%
            RamDelta = RamTarget3 - RamTarget2
            RamGive += Math.Min(RamAvailable * 0.4, RamDelta)
            RamAvailable -= RamDelta / 0.4
            If RamAvailable < 0.1 Then GoTo PreFin
            '预分配内存，阶段四，T3 ~ T3 * 2，15%
            RamDelta = RamTarget3
            RamGive += Math.Min(RamAvailable * 0.15, RamDelta)
            RamAvailable -= RamDelta / 0.15
            If RamAvailable < 0.1 Then GoTo PreFin
PreFin:
            '不低于最低值
            RamGive = Math.Round(Math.Max(RamGive, RamMininum), 1)
        Else
            '手动配置
            Dim Value As Integer = Settings.Get(Of Integer)("VersionRamCustom", Instance:=Instance)
            If Value <= 12 Then
                RamGive = Value * 0.1 + 0.3
            ElseIf Value <= 25 Then
                RamGive = (Value - 12) * 0.5 + 1.5
            ElseIf Value <= 33 Then
                RamGive = (Value - 25) * 1 + 8
            Else
                RamGive = (Value - 33) * 2 + 16
            End If
        End If
        Return RamGive
    End Function

#End Region

#Region "服务器"

    '当第三方登录更改时，清空版本列表缓存以更新版本分类
    'TODO: 这会不会导致拖拽改变第三方登录的时候版本列表缓存没有更新？
    Public Shared Sub OnVersionServerLoginChanged(Type As Integer)
        If FrmInstanceSetup Is Nothing Then Return
        WriteIni(McFolderSelected & "PCL.ini", "InstanceCache", "")
        If PageInstanceLeft.Instance Is Nothing Then Return
        PageInstanceLeft.Instance = New McInstance(PageInstanceLeft.Instance.Name).Load()
        LoaderFolderRun(McInstanceListLoader, McFolderSelected, LoaderFolderRunType.ForceRun, MaxDepth:=1, ExtraPath:="versions\")
    End Sub

    '自动替换标点
    Private Sub TextServerEnter_Change() Handles TextServerEnter.TextChanged
        Dim NewText = TextServerEnter.Text.Replace("：", ":").Replace("。", ".")
        If NewText = TextServerEnter.Text Then Return
        Dim CurrentPosition = TextServerEnter.SelectionStart '重设焦点
        TextServerEnter.Text = NewText
        TextServerEnter.SelectionStart = CurrentPosition
    End Sub

    '全局
    Private ComboServerLoginLast As Integer
    Private Sub ComboServerLogin_Changed() Handles ComboServerLogin.SelectionChanged, TextServerNide.ValidatedTextChanged, TextServerAuthServer.ValidatedTextChanged, TextServerAuthRegister.ValidatedTextChanged
        If AniControlEnabled <> 0 Then Return
        UpdateServerLoginUI()
        '检查是否输入正确，正确才触发设置改变
        If ComboServerLogin.SelectedIndex = 3 AndAlso Not TextServerNide.IsValidated Then Return
        If ComboServerLogin.SelectedIndex = 4 AndAlso Not TextServerAuthServer.IsValidated Then Return
        '检查结果是否发生改变，未改变则不触发设置改变
        If ComboServerLoginLast = ComboServerLogin.SelectedIndex Then Return
        '触发
        ComboServerLoginLast = ComboServerLogin.SelectedIndex
        Settings.Set("VersionServerLogin", ComboServerLogin.SelectedIndex, Instance:=PageInstanceLeft.Instance)
    End Sub
    Private Sub UpdateServerLoginUI()
        If LabServerNide Is Nothing Then Return
        Dim Type = ComboServerLogin.SelectedIndex
        LabServerNide.Visibility = If(Type = 3, Visibility.Visible, Visibility.Collapsed)
        TextServerNide.Visibility = If(Type = 3, Visibility.Visible, Visibility.Collapsed)
        PanServerNide.Visibility = If(Type = 3, Visibility.Visible, Visibility.Collapsed)
        LabServerAuthName.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        TextServerAuthName.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        LabServerAuthRegister.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        TextServerAuthRegister.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        LabServerAuthServer.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        TextServerAuthServer.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        BtnServerAuthLittle.Visibility = If(Type = 4, Visibility.Visible, Visibility.Collapsed)
        CardServer.TriggerForceResize()
    End Sub

    'LittleSkin
    Private Sub BtnServerAuthLittle_Click(sender As Object, e As EventArgs) Handles BtnServerAuthLittle.Click
        If TextServerAuthServer.Text <> "" AndAlso TextServerAuthServer.Text <> "https://littleskin.cn/api/yggdrasil" AndAlso
            MyMsgBox("即将把第三方登录设置覆盖为 LittleSkin 登录。" & vbCrLf & "除非你是服主，或者服主要求你这样做，否则请不要继续。" & vbCrLf & vbCrLf & "是否确实需要覆盖当前设置？",
                     "设置覆盖确认", "继续", "取消") = 2 Then Return
        TextServerAuthServer.Text = "https://littleskin.cn/api/yggdrasil"
        TextServerAuthRegister.Text = "https://littleskin.cn/auth/register"
        TextServerAuthName.Text = "LittleSkin 登录"
    End Sub

#End Region

#Region "Java 主类别和预览"

    Private Sub ReloadCurrentJava() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.ValidatedTextChanged
        PageInstanceLeft.ReloadCurrentJava()
    End Sub

    Private Sub UpdateJavaRelatedUi() Handles ComboArgumentJava.SelectionChanged, TextArgumentJavaRange.TextChanged
        RunInUi(AddressOf _UpdateJavaRelatedUi)
    End Sub
    Private Sub _UpdateJavaRelatedUi()
        Dim JavaWorker = PageInstanceLeft.CurrentJavaWorker
        Select Case ComboArgumentJava.SelectedIndex
            Case 0, 2
                HintArgumentJava.Visibility = Visibility.Visible
                TextArgumentJavaRange.Visibility = Visibility.Collapsed
                PanArgumentJavaSelect.Visibility = Visibility.Collapsed
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    If ComboArgumentJava.SelectedIndex = 0 Then
                        HintArgumentJava.Text = $"你的电脑上没有可供该版本使用的 Java，PCL 会在启动游戏时自动下载。"
                        HintArgumentJava.Theme = MyHint.Themes.Yellow
                    Else
                        HintArgumentJava.Text = $"该版本的版本文件夹中没有发现任何 Java！{vbCrLf}请点击此处打开版本文件夹，然后将 Java 文件夹复制进去。"
                        HintArgumentJava.Theme = MyHint.Themes.Red
                    End If
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 1
                HintArgumentJava.Visibility = Visibility.Visible
                TextArgumentJavaRange.Visibility = Visibility.Visible
                PanArgumentJavaSelect.Visibility = Visibility.Collapsed
                '首次设置
                If Not Settings.HasSaved("VersionArgumentJavaRange", PageInstanceLeft.Instance) Then
                    Dim DefaultRange As String = GetJavaRequirement(PageInstanceLeft.Instance).Range.ToString.Replace("-∞", "").Replace("+∞", "")
                    Settings.Set("VersionArgumentJavaRange", DefaultRange, PageInstanceLeft.Instance)
                    TextArgumentJavaRange.Text = DefaultRange
                End If
                '输入的范围有误
                If Not String.IsNullOrEmpty(TextArgumentJavaRange.ValidateResult) Then
                    HintArgumentJava.Text = $"Java 版本范围错误：{TextArgumentJavaRange.ValidateResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Red
                    Return
                End If
                '显示当前会选择的 Java
                If Not JavaWorker.LastSucceeded OrElse JavaWorker.Running Then
                    If Not JavaWorker.Running Then JavaWorker.Start()
                    HintArgumentJava.Text = $"正在查找 Java……"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                ElseIf JavaWorker.LastResult Is Nothing Then
                    HintArgumentJava.Text = $"你的电脑上没有任何 Java 符合该版本范围！{vbCrLf}如果 Mojang 提供了对应版本的 Java，PCL 会在启动游戏时自动下载。"
                    HintArgumentJava.Theme = MyHint.Themes.Yellow
                Else
                    HintArgumentJava.Text = $"将会使用：{JavaWorker.LastResult}"
                    HintArgumentJava.Theme = MyHint.Themes.Blue
                End If
            Case 3
                HintArgumentJava.Visibility = Visibility.Collapsed
                TextArgumentJavaRange.Visibility = Visibility.Collapsed
                PanArgumentJavaSelect.Visibility = Visibility.Visible
        End Select
    End Sub
    Private Sub HintArgumentJava_Click(sender As Object, e As MouseButtonEventArgs) Handles HintArgumentJava.Click
        If ComboArgumentJava.SelectedIndex = 2 Then PageInstanceOverall.OpenInstanceFolder(PageInstanceLeft.Instance)
    End Sub

#End Region

#Region "选择特定 Java 的下拉框"
    '注意：修改此处代码时需要同时修改 PageSetupLaunch.xaml.vb

    '刷新 Java 下拉框显示
    Public Sub UpdateJavaList()
        If ComboArgumentJavaSelect Is Nothing OrElse LabArgumentJava Is Nothing OrElse Not ComboArgumentJavaSelect.IsLoaded Then Return
        ComboArgumentJavaSelect.Items.Clear()
        '还需要等待搜索结束
        If JavaListRefreshWorker.Running Then
            BtnArgumentJavaSearch.IsEnabled = False
            ComboArgumentJavaSelect.IsEnabled = False
            LabArgumentJava.Text = "搜索中 …"
            Return
        End If
        '========================================== 显示结果 ==========================================
        BtnArgumentJavaSearch.IsEnabled = True
        ComboArgumentJavaSelect.IsEnabled = True
        Dim SelectedJava As Java = Configs.JavaForced.Get(PageInstanceLeft.Instance.Config)
        '更新下拉框文本
        If Not Configs.JavaList.Get().Any() Then
            LabArgumentJava.Text = "未找到 Java，点击以导入已有的 Java"
        ElseIf SelectedJava Is Nothing Then
            LabArgumentJava.Text = "点击选择 Java …"
        Else
            LabArgumentJava.Text = SelectedJava.ToString
        End If
        '更新列表
        Try
            For Each JavaEntry In Configs.JavaList.Get()
                Dim JavaItem As New MyListItem With {
                    .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Type = MyListItem.CheckType.Clickable,
                    .Tag = JavaEntry, .Title = JavaEntry.ToString}
                AddHandler JavaItem.MouseLeftButtonUp, Sub(sender As Object, e As MouseButtonEventArgs) e.Handled = True
                AddHandler JavaItem.Click,
                Sub()
                    Configs.JavaForced.Set(JavaEntry, PageInstanceLeft.Instance.Config)
                    UpdateJavaList()
                    ComboArgumentJavaSelect.IsDropDownOpen = False
                End Sub
                ComboArgumentJavaSelect.Items.Add(JavaItem)
                Dim Buttons As New List(Of MyIconButton)
                '从列表中移除按钮
                Dim IsOfficial As Boolean = PathUtils.IsParentOf($"{Paths.AppData}.minecraft\runtime\", JavaEntry.Folder)
                Dim DeleteButton As New MyIconButton With {.Logo = Logo.IconButtonStop, .Height = 24, .Width = 24}
                DeleteButton.IsEnabled = Not IsOfficial
                DeleteButton.ToolTip = If(DeleteButton.IsEnabled, "从列表中移除", "无法移除官方 Java")
                AddHandler DeleteButton.Click, Sub() ManuallyRemoveJava(JavaEntry)
                ToolTipService.SetShowOnDisabled(DeleteButton, True)
                Buttons.Add(DeleteButton)
                '打开文件夹按钮
                Dim OpenButton As New MyIconButton With {.Logo = Logo.IconButtonOpen, .LogoScale = 1.1, .Height = 24, .Width = 24}
                OpenButton.ToolTip = "打开文件夹"
                AddHandler OpenButton.Click, Sub() OpenExplorer(JavaEntry.JavaExePath)
                Buttons.Add(OpenButton)
                JavaItem.Buttons = Buttons
            Next
            Dim ImportItem As New MyListItem With {
                .FontSize = 13, .Height = 24, .IsScaleAnimationEnabled = False, .Title = " 导入电脑中已有的 Java…", .Type = MyListItem.CheckType.Clickable}
            AddHandler ImportItem.MouseLeftButtonUp,
            Sub(sender As Object, e As MouseButtonEventArgs)
                e.Handled = True
                ManuallyImportJava()
            End Sub
            ComboArgumentJavaSelect.Items.Add(ImportItem)
        Catch ex As Exception
            Logger.Error(ex, "更新 Java 下拉框失败")
        End Try
    End Sub
    Private Sub BtnAdvanceJavaSearch_Click() Handles BtnArgumentJavaSearch.Click
        ManuallySearchJava()
    End Sub

#End Region

    '版本隔离
    Private Sub ComboArgumentIndieV2_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles ComboArgumentIndieV2.SelectionChanged
        If AniControlEnabled <> 0 Then Return
        Static IsReverting As Boolean = False
        If IsReverting Then Return
        If MyMsgBox("调整版本隔离设置后，你需要游戏存档、Mod 等文件手动迁移到新的游戏文件夹中。" & vbCrLf &
                    "如果发现存档消失，把这项设置改回来就能恢复。" & vbCrLf &
                    "如果你不会迁移存档，不建议修改这项设置！",
                    "警告", "我知道我在做什么", "取消", IsWarn:=True) = 2 Then
            IsReverting = True
            If e.RemovedItems.Count > 0 Then ComboArgumentIndieV2.SelectedItem = e.RemovedItems(0)
            IsReverting = False
        End If
        '实际应用设置
        Settings.Set("VersionArgumentIndieV2", sender.SelectedIndex = 0, Instance:=PageInstanceLeft.Instance)
    End Sub

    '启动前执行命令
    Private Sub TextAdvanceRun_TextChanged(sender As Object, e As TextChangedEventArgs) Handles TextAdvanceRun.TextChanged
        CheckAdvanceRunWait.Visibility = (TextAdvanceRun.Text <> "").ToVisibility
    End Sub

    '切换到全局设置
    Private Sub BtnSwitch_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnSwitch.Click
        FrmMain.PageChange(FormMain.PageType.Setup, FormMain.PageSubType.SetupLaunch)
    End Sub

    '去除参数中的回车
    Private Sub ReplaceEnter(sender As MyTextBox, e As TextChangedEventArgs) Handles TextAdvanceJvm.TextChanged, TextAdvanceGame.TextChanged
        Dim NewText = sender.Text.ReplaceLineEndings(" ", mergeMultiple:=True)
        If NewText = sender.Text Then Return
        Dim CaretIndex = sender.CaretIndex
        sender.Text = NewText
        sender.CaretIndex = Math.Max(0, CaretIndex - 1)
    End Sub


    ' ===== 一键汉化 =====
    Private L10nBusy As Boolean = False

    Private Sub RefreshL10nUi()
        Dim engine = Settings.Get(Of Integer)("EasyL10nEngine")
        If engine < 0 OrElse engine > 1 Then engine = 0
        ComboL10nEngine.SelectedIndex = engine
        TxtL10nModel.Text = If(engine = 1, Settings.Get(Of String)("EasyL10nApiModel"), Settings.Get(Of String)("EasyL10nModel"))
        TxtL10nKey.Text = Settings.Get(Of String)("EasyL10nApiKey")
        UpdateL10nEngineUi()
    End Sub

    Private Sub UpdateL10nEngineUi()
        Dim apiMode = ComboL10nEngine.SelectedIndex = 1
        LabL10nKey.Visibility = If(apiMode, Visibility.Visible, Visibility.Collapsed)
        TxtL10nKey.Visibility = If(apiMode, Visibility.Visible, Visibility.Collapsed)
        TxtL10nModel.HintText = If(apiMode, "deepseek-chat", "qwen2.5:7b")
    End Sub

    Private Sub ComboL10nEngine_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If AniControlEnabled <> 0 OrElse ComboL10nEngine.SelectedIndex < 0 Then Return
        Settings.Set("EasyL10nEngine", ComboL10nEngine.SelectedIndex)
        RefreshL10nUi()
    End Sub

    Private Sub TxtL10nModel_TextChanged(sender As Object, e As TextChangedEventArgs)
        If AniControlEnabled <> 0 Then Return
        Settings.Set(If(ComboL10nEngine.SelectedIndex = 1, "EasyL10nApiModel", "EasyL10nModel"), TxtL10nModel.Text.Trim())
    End Sub

    Private Sub TxtL10nKey_TextChanged(sender As Object, e As TextChangedEventArgs)
        If AniControlEnabled <> 0 Then Return
        Settings.Set("EasyL10nApiKey", TxtL10nKey.Text.Trim())
    End Sub

    Private Sub BtnL10nHelp_Click(sender As Object, e As MouseButtonEventArgs)
        MyMsgBox("模型 API 是模型厂商开放的调用接口，本启动器把英文文本发给它翻译。你需要一个自己的 API Key。" & vbCrLf & vbCrLf &
                 "怎么获取（以 DeepSeek 为例）：" & vbCrLf &
                 "1. 打开 platform.deepseek.com 注册并登录" & vbCrLf &
                 "2. 左侧「API keys」→「创建 API key」，复制那串 sk- 开头的密钥" & vbCrLf &
                 "3. 回到这里粘贴到「API Key」，模型名保持 deepseek-chat" & vbCrLf &
                 "4. 在厂商页面充一点额度，用多少扣多少" & vbCrLf & vbCrLf &
                 "费用说明：翻译产生的费用由模型厂商按用量收取，不是本启动器收取。启动器不收费、不抽成、没有充值入口；你的 Key 只保存在本机，不会上传给任何人。" & vbCrLf & vbCrLf &
                 "不想花钱：翻译引擎选「本地 Ollama」，在你自己电脑上跑模型，零费用、数据不出本机（需要先装 Ollama 并拉一个模型，例如 qwen2.5:7b）。",
                 "怎么获取模型 API Key", "知道了")
    End Sub
    Private Sub BtnL10nStart_Click(sender As Object, e As MouseButtonEventArgs)
        If L10nBusy Then Hint("正在汉化，请稍等……") : Return
        Dim inst = PageInstanceLeft.Instance
        If inst Is Nothing Then Hint("请先选择一个版本") : Return
        Dim engine = Math.Max(0, ComboL10nEngine.SelectedIndex)
        Dim model = TxtL10nModel.Text.Trim()
        Dim key = TxtL10nKey.Text.Trim()
        If engine = 1 AndAlso key.Length = 0 Then
            MyMsgBox("DeepSeek API 需要先填 API Key。" & vbCrLf & "可以去 platform.deepseek.com 申请，填到上面「API Key」框里；" & vbCrLf & "不想用 API 的话，把「翻译引擎」改成「本地模型（Ollama）」。" & vbCrLf & "（免费，但要先自己装 Ollama 并拉一个模型）", "还差 API Key")
            Return
        End If
        L10nBusy = True
        BtnL10nStart.IsEnabled = False
        LabL10nStatus.Text = "准备中……"
        Dim instName = inst.Name
        RunInNewThread(
        Sub()
            Try
                Dim rep = EasyL10n.RunL10n(inst, engine, Settings.Get(Of String)("EasyL10nApiBase"), key, model, Settings.Get(Of Integer)("EasyL10nWorkers"),
                    Sub(msg) RunInUi(Sub() LabL10nStatus.Text = msg))
                RunInUi(Sub()
                            LabL10nStatus.Text = "完成：" & rep.Keys & " 条文本，翻译 " & rep.Newly & " 条，失败 " & rep.Failed & " 条，用时 " & Math.Round(rep.Seconds) & " 秒"
                            BtnL10nStart.IsEnabled = True
                            L10nBusy = False
                            MyMsgBox("汉化包已生成并启用：" & vbCrLf & rep.PackPath & vbCrLf & vbCrLf &
                                     "共 " & rep.Jars & " 个 Mod、" & rep.Keys & " 条文本，本次翻译 " & rep.Newly & " 条" &
                                     If(rep.Failed > 0, "，失败 " & rep.Failed & " 条（可以再点一次重试）", "") & "。" & vbCrLf &
                                     "进游戏就是中文了；不想要的话在 选项 → 资源包 里取消勾选。", "汉化完成")
                        End Sub)
            Catch ex As Exception
                RunInUi(Sub()
                            LabL10nStatus.Text = "失败：" & ex.Message
                            BtnL10nStart.IsEnabled = True
                            L10nBusy = False
                            MyMsgBox("汉化失败：" & ex.Message & vbCrLf & vbCrLf &
                                     If(engine = 0, "如果是连接失败，请确认 Ollama 正在运行（默认 127.0.0.1:11434），并且已经拉过模型。", "请检查 API Key、网络和余额。"),
                                     "汉化失败", IsWarn:=True)
                        End Sub)
            End Try
        End Sub, "EasyL10n")
    End Sub


    '===== 设置预设 =====
    Private Sub RefreshPresetUi()
        Try
            If ComboPresets Is Nothing Then Return
            Dim Selected = If(ComboPresets.SelectedItem?.ToString(), "")
            ComboPresets.Items.Clear()
            For Each PresetName In EasyPreset.ListPresets()
                ComboPresets.Items.Add(PresetName)
            Next
            If ComboPresets.Items.Contains(Selected) Then
                ComboPresets.SelectedItem = Selected
            ElseIf ComboPresets.Items.Count > 0 Then
                ComboPresets.SelectedIndex = 0
            End If

            RefreshPresetTargets()
        Catch ex As Exception
            Logger.Error(ex, "刷新设置预设界面失败")
        End Try
    End Sub


    Private Sub RefreshPresetTargets()
        Try
            If ComboPresetTarget Is Nothing Then Return
            Dim Target = Math.Max(0, ComboPresetTarget.SelectedIndex)
            ComboPresetTarget.Items.Clear()
            PresetTargets.Clear()
            Dim CurrentName As String = "未选择"
            If PageInstanceLeft.Instance IsNot Nothing Then CurrentName = PageInstanceLeft.Instance.Name
            ComboPresetTarget.Items.Add("当前版本（" & CurrentName & "）")
            Dim VersionsFolder = Path.Combine(McFolderSelected, "versions")
            If Directory.Exists(VersionsFolder) Then
                For Each VersionDir In Directory.GetDirectories(VersionsFolder)
                    '只认带版本 json 的文件夹
                    If Directory.GetFiles(VersionDir, "*.json").Length = 0 Then Continue For
                    PresetTargets.Add(VersionDir)
                    ComboPresetTarget.Items.Add(Path.GetFileName(VersionDir))
                Next
            End If
            ComboPresetTarget.SelectedIndex = Math.Min(Target, ComboPresetTarget.Items.Count - 1)
        Catch ex As Exception
            Logger.Error(ex, "刷新预设目标列表失败")
        End Try
    End Sub

    Private Sub ComboPresetTarget_DropDownOpened(sender As Object, e As EventArgs)
        RefreshPresetTargets()
    End Sub

    Private Function PresetTargetOptionsFile() As String
        Dim Index = ComboPresetTarget.SelectedIndex
        If Index <= 0 Then
            If PageInstanceLeft.Instance Is Nothing Then Return ""
            Return Path.Combine(PageInstanceLeft.Instance.PathIndie, "options.txt")
        End If
        If Index - 1 >= PresetTargets.Count Then Return ""
        Return Path.Combine(PresetTargets(Index - 1), "options.txt")
    End Function

    Private Sub BtnPresetSave_Click() Handles BtnPresetSave.Click
        Try
            If PageInstanceLeft.Instance Is Nothing Then Return
            Dim Name = EasyPreset.NextPresetName()
            Dim ErrMsg = EasyPreset.SavePreset(Name, QuickOptionsFile)
            If ErrMsg = "" Then
                LabPresetStatus.Text = "已保存为「" & Name & "」"
                RefreshPresetUi()
                ComboPresets.SelectedItem = Name
            Else
                LabPresetStatus.Text = "保存失败：" & ErrMsg
            End If
        Catch ex As Exception
            Logger.Error(ex, "保存设置预设失败")
        End Try
    End Sub

    Private Sub BtnPresetApply_Click() Handles BtnPresetApply.Click
        Try
            If ComboPresets.SelectedItem Is Nothing Then
                LabPresetStatus.Text = "还没有预设，先点左边的保存"
                Return
            End If
            Dim TargetFile = PresetTargetOptionsFile()
            If TargetFile = "" Then Return
            Dim ErrMsg = EasyPreset.ApplyPreset(ComboPresets.SelectedItem.ToString(), TargetFile)
            If ErrMsg = "" Then
                LabPresetStatus.Text = "已套用到「" & ComboPresetTarget.SelectedItem.ToString() & "」"
                If ComboPresetTarget.SelectedIndex <= 0 Then LoadQuickOptions()
            Else
                LabPresetStatus.Text = "套用失败：" & ErrMsg
            End If
        Catch ex As Exception
            Logger.Error(ex, "套用设置预设失败")
        End Try
    End Sub

    Private Sub BtnPresetDelete_Click() Handles BtnPresetDelete.Click
        Try
            If ComboPresets.SelectedItem Is Nothing Then Return
            Dim Name = ComboPresets.SelectedItem.ToString()
            If MyMsgBox("确定删除设置预设「" & Name & "」吗？", "删除预设", "删除", "取消", IsWarn:=True) <> 1 Then Return
            Dim ErrMsg = EasyPreset.DeletePreset(Name)
            If ErrMsg = "" Then
                LabPresetStatus.Text = "已删除「" & Name & "」"
                RefreshPresetUi()
            Else
                LabPresetStatus.Text = "删除失败：" & ErrMsg
            End If
        Catch ex As Exception
            Logger.Error(ex, "删除设置预设失败")
        End Try
    End Sub

End Class
