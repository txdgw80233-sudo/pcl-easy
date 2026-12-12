Imports System.Runtime.InteropServices
Imports System.Windows.Interop
Imports System.Windows.Media
Imports System.Windows.Threading

''' <summary>
''' 界面风格：0 默认，1 Windows 11 风格，2 iOS 液态玻璃。
''' 在主题配色之上再加一层「表面」风格：窗口背景、毛玻璃特效、卡片与按钮圆角。
''' </summary>
Public Module EasySkin

    ' 给主窗体上底色；壁纸开着时让位给壁纸，不改 PanForm
    Private Sub SetFormBackdrop(b As Brush)
        If FrmMain Is Nothing OrElse FrmMain.PanForm Is Nothing Then Return
        If EasyWallpaper.IsOn() <> 0 Then Return
        FrmMain.PanForm.Background = b
    End Sub

    Public Const StyleDefault As Integer = 0
    Public Const StyleWindows As Integer = 1
    Public Const StyleGlass As Integer = 2

    '当前风格与卡片/按钮参数（MyCard、MyButton 会读取）
    Public StyleNow As Integer = StyleDefault
    Public CardRadius As Double = 5
    Public CardAlpha As Byte = 245
    Public CardColor As Color = Colors.White
    Public BtnRadius As Double = 3

    '深色模式
    Public DarkNow As Boolean = False

    ''' <summary>
    ''' 切换深色模式。
    ''' </summary>
    Public Sub OnDarkChanged()
        Try
            DarkNow = Settings.Get(Of Boolean)("EasyDarkMode")
        Catch
        End Try
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 主题颜色刷新完成后重新叠加深色（ThemeRefresh 会重建画笔，必须再压一次）。
    ''' </summary>
    Public Sub OnThemeRefreshDone()
        RunInUi(
        Sub()
            Try
                Logger.Info("ApplySurface 守卫：Frm=" & (FrmMain Is Nothing).ToString() & " PanForm=" & (FrmMain IsNot Nothing AndAlso FrmMain.PanForm Is Nothing).ToString() & " Loaded=" & (FrmMain IsNot Nothing AndAlso FrmMain.IsLoaded).ToString())
            If FrmMain Is Nothing OrElse FrmMain.PanForm Is Nothing Then Return
                If DarkNow Then ApplyDark() Else RestoreLightBrushes()
            Catch ex As Exception
                Logger.Warn("深色模式应用失败：" & ex.Message)
            End Try
        End Sub)
    End Sub

    Public Sub SetDarkMode(Enable As Boolean)
        Settings.Set("EasyDarkMode", Enable)
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 设置主题色（Hue/Sat）。传 -1 表示恢复该界面风格的默认配色。
    ''' </summary>
    ''' <summary>打开自定义取色窗：RGB 滑条，确定后换算成 HSL 应用到主题色。</summary>
    Public Sub PickCustomColor()
        Dim h As Integer = 210
        Dim sat As Integer = 85
        Try
            h = Settings.Get(Of Integer)("EasyThemeHue")
            sat = Settings.Get(Of Integer)("EasyThemeSat")
        Catch
        End Try
        If h < 0 Then h = 210
        If sat < 0 Then sat = 85
        Dim initial As Color = CType(New MyColor().FromHSL2(h, sat, 55), Color)
        Dim w As New Windows.EasyColorWindow(initial)
        If FrmMain IsNot Nothing Then w.Owner = FrmMain
        w.ShowDialog()
        If Not w.Confirmed Then Return
        Dim hsl = Windows.EasyColorWindow.RgbToHsl(w.ResultColor)
        Dim satOut As Integer = hsl.S
        If satOut < 20 Then satOut = 20
        If satOut > 95 Then satOut = 95
        SetThemeColor(hsl.H, satOut)
    End Sub

    Public Sub SetThemeColor(Hue As Integer, Sat As Integer)
        Settings.Set("EasyThemeHue", Hue)
        Settings.Set("EasyThemeSat", Sat)
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 主题色设置被改动（含导入设置）时重新应用。
    ''' </summary>
    Public Sub OnThemeColorChanged(Value As Object)
        Apply(StyleNow)
    End Sub

    ''' <summary>
    ''' 设置项变化时由 Settings 调用。
    ''' </summary>
    Public Sub OnStyleChanged(Value As Object)
        Dim Style As Integer = StyleDefault
        Try
            If Value IsNot Nothing Then Style = CInt(Value)
        Catch
        End Try
        Apply(Style)
    End Sub

    ''' <summary>
    ''' 应用界面风格。不传参数时读取设置里的值。
    ''' </summary>
    Public Sub Apply(Optional Style As Integer = -1)
        '只保留默认风格：Windows 11 / iOS 玻璃 已移除
        Try
            If Settings.Get(Of Integer)("EasyUiStyle") <> StyleDefault Then Settings.Set("EasyUiStyle", StyleDefault)
        Catch
        End Try
        Style = StyleDefault
        StyleNow = Style
        '先按风格换一套配色，再由 ApplySurface 覆盖表面
        Select Case Style
            Case StyleWindows
                ColorHue = 210 : ColorSat = 62 : ColorLightAdjust = -5 : ColorHueTopbarDelta = 0
            Case StyleGlass
                ColorHue = 211 : ColorSat = 88 : ColorLightAdjust = 4 : ColorHueTopbarDelta = 0
            Case Else
                ColorHue = 210 : ColorSat = 85 : ColorLightAdjust = 0 : ColorHueTopbarDelta = 0
        End Select
        '主题色覆盖：用户选过色就压过风格默认值
        Try
            Dim HueOver As Integer = Settings.Get(Of Integer)("EasyThemeHue")
            Dim SatOver As Integer = Settings.Get(Of Integer)("EasyThemeSat")
            If HueOver >= 0 Then ColorHue = HueOver
            If SatOver >= 0 Then ColorSat = SatOver
        Catch
        End Try
        Try
            DarkNow = Settings.Get(Of Boolean)("EasyDarkMode")
        Catch
            DarkNow = False
        End Try
        Logger.Info("EasySkin 应用：Style=" & Style & " Dark=" & DarkNow.ToString() & " Hue=" & ColorHue & " Sat=" & ColorSat)
        ThemeNow = -1 '强制重新计算颜色
        ThemeRefresh(Style)
        RunInUi(AddressOf ApplySurface)
    End Sub

    ''' <summary>
    ''' 覆盖窗口与控件的表面样式（在 ThemeRefresh 之后执行）。
    ''' </summary>
    Private Sub ApplySurface()
        Logger.Info("EasySkin ApplySurface 进入")
        Try
            If FrmMain Is Nothing OrElse FrmMain.PanForm Is Nothing Then Return
            Dim R = Application.Current.Resources
            Select Case StyleNow
                Case StyleWindows
                    CardRadius = 8 : CardAlpha = 255 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 4
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    FrmMain.PanTitle.Background = New SolidColorBrush(CType(Color2, Color))
                    SetFormBackdrop(New SolidColorBrush(Color.FromArgb(210, 243, 243, 243)))
                    R("ColorBrush1") = New SolidColorBrush(Color.FromRgb(229, 229, 229))
                    SetBackdrop(FrmMain, 2) 'Mica
                Case StyleGlass
                    CardRadius = 24 : CardAlpha = 150 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 999
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    FrmMain.PanTitle.Background = New LinearGradientBrush(CType(Color2, Color), CType(Color4, Color), New Point(0, 0), New Point(1, 0))
                    SetFormBackdrop(New SolidColorBrush(Color.FromArgb(88, 255, 255, 255)))
                    R("ColorBrush1") = New SolidColorBrush(Color.FromArgb(46, 60, 60, 67))
                    SetBackdrop(FrmMain, 4) 'Acrylic
                Case Else
                    CardRadius = 5 : CardAlpha = 245 : CardColor = Color.FromRgb(255, 255, 255) : BtnRadius = 3
                    R("EasyBtnRadius") = New CornerRadius(BtnRadius)
                    SetBackdrop(FrmMain, 0)
            End Select
            If DarkNow Then
                ApplyDark()
            Else
                ApplyLightSurface()
            End If
            RefreshCards(FrmMain)
            '子窗口（版本设置、AI、联机等）如果是在深色时打开的，也要跟着换肤
            Try
                For Each W As System.Windows.Window In Application.Current.Windows
                    If W IsNot FrmMain Then RefreshCards(W)
                Next
            Catch
            End Try
        Catch ex As Exception
            Logger.Warn(ex, "应用界面风格失败")
        End Try
    End Sub

    ''' <summary>
    ''' 浅色模式：把主色/背景重新写回，避免从深色切回来时残留深色笔刷或透明背景。
    ''' </summary>
    Private Sub ApplyLightSurface()
        Tint("ColorBrush1", CType(Color1, Color))
        Tint("ColorBrush2", CType(Color2, Color))
        Tint("ColorBrush3", CType(Color3, Color))
        Tint("ColorBrush4", CType(Color4, Color))
        Tint("ColorBrush5", CType(Color5, Color))
        Tint("ColorBrush6", CType(Color6, Color))
        Tint("ColorBrush7", CType(Color7, Color))
        Tint("ColorBrush8", CType(Color8, Color))
        Tint("ColorBrushBg0", CType(ColorBg0, Color))
        Tint("ColorBrushBg1", CType(ColorBg1, Color))
        Application.Current.Resources("ColorObject1") = CType(Color1, Color)
        RestoreLightBrushes()
        '主页面背景（与 ThemeRefreshMain 的彩色渐变保持一致）
        Try
            Dim B As New System.Windows.Media.LinearGradientBrush With {.EndPoint = New Point(0.1, 1), .StartPoint = New Point(0.9, 0)}
            B.GradientStops.Add(New GradientStop With {.Offset = -0.1, .Color = New MyColor().FromHSL2(ColorHue - 15, ColorSat * 0.8, 91)})
            B.GradientStops.Add(New GradientStop With {.Offset = 0.4, .Color = New MyColor().FromHSL2(ColorHue, ColorSat * 0.8, 91)})
            B.GradientStops.Add(New GradientStop With {.Offset = 1.1, .Color = New MyColor().FromHSL2(ColorHue + 15, ColorSat * 0.8, 91)})
            SetFormBackdrop(B)
        Catch ex As Exception
            Logger.Warn("恢复浅色背景失败：" & ex.Message)
        End Try
    End Sub

    ''' <summary>
    ''' 深色模式：把浅色系资源整体换成深色系，文字反过来。
    ''' </summary>
    ''' <summary>
    ''' 深色模式下改现有画笔的颜色，而不是换新画笔：
    ''' 已经创建出来的控件缓存的是画笔引用，只有改颜色它们才会跟着变。
    ''' </summary>
    Private Sub Tint(key As String, c As Color)
        Dim B = TryCast(Application.Current.Resources(key), SolidColorBrush)
        If B IsNot Nothing AndAlso Not B.IsFrozen Then
            B.Color = c
        Else
            Application.Current.Resources(key) = New SolidColorBrush(c)
        End If
    End Sub

    Private Sub ApplyDark()
        Logger.Info("ApplyDark start")
        Tint("ColorBrush1", Color.FromRgb(&HF2, &HF2, &HF5))
        Application.Current.Resources("ColorObject1") = Color.FromRgb(&HF2, &HF2, &HF5)
        Tint("ColorBrush2", CType(Color5, Color))
        Tint("ColorBrush3", CType(Color6, Color))
        Tint("ColorBrush4", CType(Color5, Color))
        Tint("ColorBrush5", Color.FromRgb(&H38, &H38, &H40))
        Tint("ColorBrush6", Color.FromRgb(&H30, &H30, &H38))
        Tint("ColorBrush7", Color.FromRgb(&H28, &H28, &H2E))
        Tint("ColorBrush8", Color.FromRgb(&H22, &H22, &H27))
        Tint("ColorBrushBg0", Color.FromRgb(&H4E, &H4E, &H58))
        Tint("ColorBrushBg1", Color.FromArgb(&H90, &H22, &H22, &H27))
        Tint("ColorBrushGray1", Color.FromRgb(&HF5, &HF5, &HF8))
        Tint("ColorBrushGray2", Color.FromRgb(&HD8, &HD8, &HE0))
        Tint("ColorBrushGray3", Color.FromRgb(&HC2, &HC2, &HCB))
        Tint("ColorBrushGray4", Color.FromRgb(&HAB, &HAB, &HB5))
        Tint("ColorBrushGray5", Color.FromRgb(&H8C, &H8C, &H96))
        Tint("ColorBrushGray6", Color.FromRgb(&H55, &H55, &H5E))
        Tint("ColorBrushGray7", Color.FromRgb(&H46, &H46, &H4F))
        Tint("ColorBrushGray8", Color.FromRgb(&H3A, &H3A, &H43))
        Tint("ColorBrushHalfWhite", Color.FromArgb(&H22, 255, 255, 255))
        Tint("ColorBrushSemiWhite", Color.FromArgb(&H38, 255, 255, 255))
        Tint("ColorBrushBackgroundTransparentSidebar", Color.FromArgb(&HB8, &H16, &H16, &H1B))
        Tint("ColorBrushDialog", Color.FromRgb(&H2E, &H2E, &H35))
        Logger.Info("ApplyDark pan")
        Try
            SetFormBackdrop(New SolidColorBrush(Color.FromRgb(&H1B, &H1B, &H1F)))
            '主页面背景可能被 ThemeRefreshMain 的延迟绘制覆盖，再压一次（低优先级，保证最后执行）
            FrmMain.Dispatcher.BeginInvoke(New Action(Sub()
                If DarkNow AndAlso FrmMain IsNot Nothing AndAlso FrmMain.PanForm IsNot Nothing Then
                    SetFormBackdrop(New SolidColorBrush(Color.FromRgb(&H1B, &H1B, &H1F)))
                End If
            End Sub), System.Windows.Threading.DispatcherPriority.Background)
        Catch ex As Exception
            Logger.Warn("ApplyDark pan 失败：" & ex.Message)
        End Try
        CardColor = Color.FromRgb(&H2B, &H2B, &H31) : CardAlpha = 255
        Logger.Info("ApplyDark done")
    End Sub

    ''' <summary>
    ''' 退出深色模式：把灰阶与半透明色改回浅色主题的色值。
    ''' </summary>
    Private Sub RestoreLightBrushes()
        Tint("ColorBrushBackgroundTransparentSidebar", Color.FromArgb(&HF1, 255, 255, 255))
        Tint("ColorBrushDialog", Color.FromRgb(&HFB, &HFB, &HFB))
        Tint("ColorBrushGray1", Color.FromRgb(&H40, &H40, &H40))
        Tint("ColorBrushGray2", Color.FromRgb(&H73, &H73, &H73))
        Tint("ColorBrushGray3", Color.FromRgb(&H8C, &H8C, &H8C))
        Tint("ColorBrushGray4", Color.FromRgb(&HA6, &HA6, &HA6))
        Tint("ColorBrushGray5", Color.FromRgb(&HCC, &HCC, &HCC))
        Tint("ColorBrushGray6", Color.FromRgb(&HEB, &HEB, &HEB))
        Tint("ColorBrushGray7", Color.FromRgb(&HF0, &HF0, &HF0))
        Tint("ColorBrushGray8", Color.FromRgb(&HF5, &HF5, &HF5))
        Tint("ColorBrushHalfWhite", Color.FromArgb(&H55, 255, 255, 255))
        Tint("ColorBrushSemiWhite", Color.FromArgb(&HBB, 255, 255, 255))
        If StyleNow = StyleDefault Then
            Try
                FrmMain.PanForm.Background = Brushes.Transparent
            Catch
            End Try
        End If
    End Sub

    ''' <summary>
    ''' 让已经创建出来的卡片立即换肤（新打开的页面本来就会用新参数）。
    ''' </summary>
    Private Sub RefreshCards(Root As DependencyObject)
        If Root Is Nothing Then Return
        Dim Count = VisualTreeHelper.GetChildrenCount(Root)
        For i = 0 To Count - 1
            Dim Child = VisualTreeHelper.GetChild(Root, i)
            Dim Card = TryCast(Child, MyCard)
            If Card IsNot Nothing Then Card.ApplySkin()
            RefreshCards(Child)
        Next
    End Sub

    '#Region "窗口毛玻璃"

    Private Const DWMWA_SYSTEMBACKDROP_TYPE As Integer = 38
    Private Const WCA_ACCENT_POLICY As Integer = 19
    Private Const ACCENT_DISABLED As Integer = 0
    Private Const ACCENT_ENABLE_ACRYLICBLURBEHIND As Integer = 4

    Private Structure AccentPolicy
        Public AccentState As Integer
        Public AccentFlags As Integer
        Public GradientColor As Integer
        Public AnimationId As Integer
    End Structure

    Private Structure WindowCompositionAttributeData
        Public Attribute As Integer
        Public Data As IntPtr
        Public SizeOfData As Integer
    End Structure

    <DllImport("dwmapi.dll")>
    Private Function DwmSetWindowAttribute(hwnd As IntPtr, attr As Integer, ByRef value As Integer, size As Integer) As Integer
    End Function

    <DllImport("user32.dll")>
    Private Function SetWindowCompositionAttribute(hwnd As IntPtr, ByRef data As WindowCompositionAttributeData) As Integer
    End Function

    ''' <summary>
    ''' 0 关闭；2 Mica（Windows 11）；4 亚克力模糊。
    ''' </summary>
    Private Sub SetBackdrop(Window As Window, Kind As Integer)
        Try
            Dim Hwnd = New WindowInteropHelper(Window).Handle
            If Hwnd = IntPtr.Zero Then Return
            If Kind = 2 Then
                Dim Value As Integer = 2
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_DISABLED, 0)
            ElseIf Kind = 4 Then
                Dim Value As Integer = 0
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_ENABLE_ACRYLICBLURBEHIND, &H99FFFFFF)
            Else
                Dim Value As Integer = 0
                DwmSetWindowAttribute(Hwnd, DWMWA_SYSTEMBACKDROP_TYPE, Value, 4)
                SetAccent(Hwnd, ACCENT_DISABLED, 0)
            End If
        Catch ex As Exception
            Logger.Warn(ex, "设置窗口背景特效失败（系统可能不支持）")
        End Try
    End Sub

    Private Sub SetAccent(Hwnd As IntPtr, State As Integer, Tint As Integer)
        Dim Policy As New AccentPolicy With {.AccentState = State, .AccentFlags = 2, .GradientColor = Tint}
        Dim Size = Marshal.SizeOf(GetType(AccentPolicy))
        Dim Ptr = Marshal.AllocHGlobal(Size)
        Try
            Marshal.StructureToPtr(Policy, Ptr, False)
            Dim Data As New WindowCompositionAttributeData With {.Attribute = WCA_ACCENT_POLICY, .Data = Ptr, .SizeOfData = Size}
            SetWindowCompositionAttribute(Hwnd, Data)
        Finally
            Marshal.FreeHGlobal(Ptr)
        End Try
    End Sub

    '#End Region

End Module
