Imports System.Runtime.InteropServices
Imports System.Windows.Input

''' <summary>
''' 指令工坊：按当前运行的游戏版本生成指令，并提供全局热键唤起的小窗口。
''' </summary>
Public Module EasyCmds

    Public Const StudioHotkeyText As String = "Ctrl+Alt+M"
    Public StudioHotkeyActual As String = ""
    Public StudioHotkeyDisplay As String = ""

    ''' <summary>常见物品（key 为注册名，不含 minecraft:）</summary>
    Private _items As String() = {
        "diamond_sword", "diamond_pickaxe", "diamond_axe", "diamond_shovel", "diamond_helmet", "diamond_chestplate",
        "diamond_leggings", "diamond_boots", "netherite_sword", "netherite_pickaxe", "netherite_chestplate",
        "iron_sword", "iron_pickaxe", "iron_helmet", "iron_chestplate", "bow", "crossbow", "arrow", "shield",
        "golden_apple", "enchanted_golden_apple", "bread", "cooked_beef", "ender_pearl", "ender_eye",
        "torch", "oak_planks", "cobblestone", "dirt", "stone", "glass", "oak_log", "coal", "iron_ingot",
        "gold_ingot", "diamond", "netherite_ingot", "emerald", "redstone", "lapis_lazuli", "stick",
        "crafting_table", "furnace", "chest", "hopper", "anvil", "enchanting_table", "beacon", "tnt", "water_bucket"}

    Public ReadOnly Effects As String() = {
        "speed", "slowness", "haste", "mining_fatigue", "strength", "instant_health", "instant_damage",
        "jump_boost", "nausea", "regeneration", "resistance", "fire_resistance", "water_breathing",
        "invisibility", "blindness", "night_vision", "hunger", "weakness", "poison", "wither",
        "health_boost", "absorption", "saturation", "glowing", "levitation", "slow_falling", "luck"}

    Public ReadOnly Entities As String() = {
        "zombie", "skeleton", "creeper", "spider", "enderman", "witch", "slime", "blaze", "ghast",
        "pig", "cow", "sheep", "chicken", "horse", "wolf", "cat", "villager", "iron_golem",
        "item", "armor_stand", "boat", "minecart", "tnt", "lightning_bolt", "fireball"}

    Public ReadOnly Structures As String() = {
        "village", "desert_pyramid", "jungle_temple", "stronghold", "monument", "mansion", "mineshaft",
        "fortress", "bastion_remnant", "end_city", "shipwreck", "ruined_portal", "ocean_ruin", "buried_treasure"}

    Public ReadOnly GameRules As String() = {
        "keepInventory", "doDaylightCycle", "doWeatherCycle", "doMobSpawning", "mobGriefing",
        "doFireTick", "showCoordinates", "naturalRegeneration", "doImmediateRespawn",
        "spawnRadius", "randomTickSpeed", "commandBlockOutput", "sendCommandFeedback", "fallDamage"}


    Private Const MOD_ALT As UInteger = 1UI
    Private Const MOD_CONTROL As UInteger = 2UI
    Private Const MOD_SHIFT As UInteger = 4UI
    Private Const WM_HOTKEY As Integer = &H312
    Private HotkeyId As Integer = &H4D43
    Private StudioHook As Interop.HwndSource
    Private HotkeyHandle As IntPtr = IntPtr.Zero
    Private HookAdded As Boolean = False

    <DllImport("user32.dll", SetLastError:=True)> Private Function RegisterHotKey(hWnd As IntPtr, id As Integer, fsModifiers As UInteger, vk As UInteger) As Boolean
    End Function
    <DllImport("user32.dll")> Private Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
    End Function

    ' 当前设置的快捷键文本（默认 Ctrl+Alt+K）
    Public Function HotkeySetting() As String
        Try
            Dim T = Settings.Get(Of String)("EasyStudioHotkey")
            If Not String.IsNullOrWhiteSpace(T) Then Return T.Trim()
        Catch
        End Try
        Return "Ctrl+Alt+K"
    End Function

    ''' <summary>从内置的全量物品表（items_zh.txt，取自游戏官方中文语言文件）加载物品名单。</summary>
    Private Sub LoadFullItems()
        Try
            Dim Asm = Reflection.Assembly.GetExecutingAssembly()
            Dim S As IO.Stream = Nothing
            For Each N In Asm.GetManifestResourceNames()
                If N.EndsWith("items_zh.txt", StringComparison.OrdinalIgnoreCase) Then
                    S = Asm.GetManifestResourceStream(N)
                    Exit For
                End If
            Next
            If S Is Nothing Then
                Logger.Info("指令工坊：未找到内置物品表，使用精简版")
                Exit Sub
            End If
            Using S
                Using R As New IO.StreamReader(S, Text.Encoding.UTF8)
                    Dim D As New Dictionary(Of String, String)
                    Do While Not R.EndOfStream
                        Dim Line = R.ReadLine()
                        If String.IsNullOrWhiteSpace(Line) Then Continue Do
                        Dim Parts = Line.Split(ControlChars.Tab)
                        If Parts.Length < 2 Then Continue Do
                        Dim Idn = Parts(0).Trim(), Cn = Parts(1).Trim()
                        If Idn = "" OrElse Cn = "" Then Continue Do
                        D(Idn) = Cn
                        If Not CnNames.ContainsKey(Idn) Then CnNames(Idn) = Cn
                        If Not CnNamesBack.ContainsKey(Cn) Then CnNamesBack(Cn) = Idn
                    Loop
                    If D.Count = 0 Then Exit Sub
                    Dim Lst As New List(Of String)(D.Keys)
                    Lst.Sort(Function(A, B) String.Compare(CnDisplay(A), CnDisplay(B), StringComparison.CurrentCulture))
                    _items = Lst.ToArray()
                    Logger.Info("指令工坊：已加载物品 " & _items.Length & " 条")
                End Using
            End Using
        Catch ex As Exception
        End Try
    End Sub

    Private _itemsLoaded As Boolean

    Public ReadOnly Property Items As String()
        Get
            If Not _itemsLoaded Then
                _itemsLoaded = True
                LoadFullItems()
            End If
            Return _items
        End Get
    End Property

    ''' <summary>注册名 → 中文名（指令工坊显示用，官方译名）</summary>
    Private ReadOnly CnNames As New Dictionary(Of String, String) From {
        {"diamond_sword", "钻石剑"}, {"diamond_pickaxe", "钻石镐"}, {"diamond_axe", "钻石斧"},
        {"diamond_shovel", "钻石锹"}, {"diamond_helmet", "钻石头盔"}, {"diamond_chestplate", "钻石胸甲"},
        {"diamond_leggings", "钻石护腿"}, {"diamond_boots", "钻石靴子"}, {"netherite_sword", "下界合金剑"},
        {"netherite_pickaxe", "下界合金镐"}, {"netherite_chestplate", "下界合金胸甲"}, {"iron_sword", "铁剑"},
        {"iron_pickaxe", "铁镐"}, {"iron_helmet", "铁头盔"}, {"iron_chestplate", "铁胸甲"}, {"bow", "弓"},
        {"crossbow", "弩"}, {"arrow", "箭"}, {"shield", "盾牌"}, {"golden_apple", "金苹果"},
        {"enchanted_golden_apple", "附魔金苹果"}, {"bread", "面包"}, {"cooked_beef", "牛排"},
        {"ender_pearl", "末影珍珠"}, {"ender_eye", "末影之眼"}, {"torch", "火把"}, {"oak_planks", "橡木木板"},
        {"cobblestone", "圆石"}, {"dirt", "泥土"}, {"stone", "石头"}, {"glass", "玻璃"}, {"oak_log", "橡木原木"},
        {"coal", "煤炭"}, {"iron_ingot", "铁锭"}, {"gold_ingot", "金锭"}, {"diamond", "钻石"},
        {"netherite_ingot", "下界合金锭"}, {"emerald", "绿宝石"}, {"redstone", "红石"}, {"lapis_lazuli", "青金石"},
        {"stick", "木棍"}, {"crafting_table", "工作台"}, {"furnace", "熔炉"}, {"chest", "箱子"}, {"hopper", "漏斗"},
        {"anvil", "铁砧"}, {"enchanting_table", "附魔台"}, {"beacon", "信标"}, {"tnt", "TNT 炸药"},
        {"water_bucket", "水桶"},
        {"speed", "速度"}, {"slowness", "缓慢"}, {"haste", "急迫"}, {"mining_fatigue", "挖掘疲劳"},
        {"strength", "力量"}, {"instant_health", "瞬间治疗"}, {"instant_damage", "瞬间伤害"},
        {"jump_boost", "跳跃提升"}, {"nausea", "反胃"}, {"regeneration", "生命恢复"}, {"resistance", "抗性提升"},
        {"fire_resistance", "抗火"}, {"water_breathing", "水下呼吸"}, {"invisibility", "隐身"},
        {"blindness", "失明"}, {"night_vision", "夜视"}, {"hunger", "饥饿"}, {"weakness", "虚弱"},
        {"poison", "中毒"}, {"wither", "凋零"}, {"health_boost", "生命提升"}, {"absorption", "伤害吸收"},
        {"saturation", "饱和"}, {"glowing", "发光"}, {"levitation", "飘浮"}, {"slow_falling", "缓降"},
        {"luck", "幸运"},
        {"zombie", "僵尸"}, {"skeleton", "骷髅"}, {"creeper", "苦力怕"}, {"spider", "蜘蛛"},
        {"enderman", "末影人"}, {"witch", "女巫"}, {"slime", "史莱姆"}, {"blaze", "烈焰人"}, {"ghast", "恶魂"},
        {"pig", "猪"}, {"cow", "牛"}, {"sheep", "羊"}, {"chicken", "鸡"}, {"horse", "马"}, {"wolf", "狼"},
        {"cat", "猫"}, {"villager", "村民"}, {"iron_golem", "铁傀儡"}, {"item", "掉落物"},
        {"armor_stand", "盔甲架"}, {"boat", "船"}, {"minecart", "矿车"}, {"lightning_bolt", "闪电"},
        {"fireball", "火球"},
        {"village", "村庄"}, {"desert_pyramid", "沙漠神殿"}, {"jungle_temple", "丛林神庙"},
        {"stronghold", "要塞"}, {"monument", "海底神殿"}, {"mansion", "林地府邸"}, {"mineshaft", "废弃矿井"},
        {"fortress", "下界要塞"}, {"bastion_remnant", "堡垒遗迹"}, {"end_city", "末地城"}, {"shipwreck", "沉船"},
        {"ruined_portal", "废弃传送门"}, {"ocean_ruin", "海底废墟"}, {"buried_treasure", "埋藏的宝藏"},
        {"keepInventory", "死亡不掉落"}, {"doDaylightCycle", "昼夜循环"}, {"doWeatherCycle", "天气循环"},
        {"doMobSpawning", "生物自然生成"}, {"mobGriefing", "生物破坏方块"}, {"doFireTick", "火焰蔓延"},
        {"showCoordinates", "显示坐标"}, {"naturalRegeneration", "自然回血"},
        {"doImmediateRespawn", "立即重生"}, {"spawnRadius", "出生点范围"}, {"randomTickSpeed", "随机刻速度"},
        {"commandBlockOutput", "命令方块输出"}, {"sendCommandFeedback", "命令执行反馈"}, {"fallDamage", "摔落伤害"},
        {"survival", "生存"}, {"creative", "创造"}, {"adventure", "冒险"}, {"spectator", "旁观"},
        {"peaceful", "和平"}, {"easy", "简单"}, {"normal", "普通"}, {"hard", "困难"},
        {"day", "白天"}, {"noon", "正午"}, {"night", "夜晚"}, {"midnight", "午夜"},
        {"clear", "晴天"}, {"rain", "下雨"}, {"thunder", "雷暴"},
        {"structure", "结构"}, {"biome", "生物群系"},
        {"true", "开"}, {"false", "关"}}

    Private ReadOnly CnNamesBack As Dictionary(Of String, String) = BuildCnBack()

    Private Function BuildCnBack() As Dictionary(Of String, String)
        Dim D As New Dictionary(Of String, String)
        For Each Pair In CnNames
            If Not D.ContainsKey(Pair.Value) Then D(Pair.Value) = Pair.Key
        Next
        Return D
    End Function

    ''' <summary>把注册名转成中文显示名；没有对应项时原样返回。</summary>
    Public Function CnDisplay(Id As String) As String
        If String.IsNullOrEmpty(Id) Then Return Id
        Dim Cn As String = Nothing
        If CnNames.TryGetValue(Id, Cn) Then Return Cn
        Return Id
    End Function

    ''' <summary>把界面上的中文（或“中文（id）”）还原成注册名。</summary>
    Public Function RawId(Text As String) As String
        If String.IsNullOrEmpty(Text) Then Return Text
        Dim T = Text.Trim()
        Dim I = T.LastIndexOf("（"c)
        If I >= 0 AndAlso T.EndsWith("）") Then Return T.Substring(I + 1, T.Length - I - 2).Trim()
        Dim Id As String = Nothing
        If CnNamesBack.TryGetValue(T, Id) Then Return Id
        Return T
    End Function


    ' 解析 Ctrl+Alt+K / Alt+M / F8 这类文本；失败返回 False
    Private Function ParseHotkey(Text As String, ByRef Mods As UInteger, ByRef Vk As UInteger, ByRef Display As String) As Boolean
        Mods = 0UI : Vk = 0UI : Display = ""
        If String.IsNullOrWhiteSpace(Text) Then Return False
        Dim Parts = Text.Split("+"c)
        Dim KeyPart As String = Parts(Parts.Length - 1).Trim()
        For I = 0 To Parts.Length - 2
            Select Case Parts(I).Trim().ToLowerInvariant()
                Case "ctrl", "control" : Mods = Mods Or MOD_CONTROL
                Case "alt" : Mods = Mods Or MOD_ALT
                Case "shift" : Mods = Mods Or MOD_SHIFT
                Case Else : Return False
            End Select
        Next
        Dim Name As String = ""
        If KeyPart.Length = 1 Then
            Dim C = Char.ToUpperInvariant(KeyPart(0))
            If (C >= "A"c AndAlso C <= "Z"c) Then Vk = CUInt(AscW(C)) : Name = C
            If (C >= "0"c AndAlso C <= "9"c) Then Vk = CUInt(AscW(C)) : Name = C
        ElseIf KeyPart.ToUpperInvariant().StartsWith("F") AndAlso IsNumeric(KeyPart.Substring(1)) Then
            Dim N = Integer.Parse(KeyPart.Substring(1))
            If N >= 1 AndAlso N <= 12 Then Vk = CUInt(&H70 + N - 1) : Name = "F" & N
        ElseIf KeyPart.ToUpperInvariant() = "SPACE" Then
            Vk = &H20UI : Name = "Space"
        End If
        If Vk = 0UI Then Return False
        Dim Prefix As String = ""
        If (Mods And MOD_CONTROL) <> 0 Then Prefix &= "Ctrl+"
        If (Mods And MOD_ALT) <> 0 Then Prefix &= "Alt+"
        If (Mods And MOD_SHIFT) <> 0 Then Prefix &= "Shift+"
        Display = Prefix & Name
        Return True
    End Function

    ' 注册（或重新注册）全局热键
    Public Function ApplyHotkey(Text As String, Optional Silent As Boolean = False) As Boolean
        Try
            If HotkeyHandle = IntPtr.Zero Then Return False
            UnregisterHotKey(HotkeyHandle, HotkeyId)
            Dim Mods As UInteger, Vk As UInteger, Display As String
            If Not ParseHotkey(Text, Mods, Vk, Display) Then
                If Not Silent Then Hint("快捷键格式不对，例如 Ctrl+Alt+K、Alt+M、F8", HintType.Red)
                Return False
            End If
            If RegisterHotKey(HotkeyHandle, HotkeyId, Mods, Vk) Then
                StudioHotkeyActual = Display
                StudioHotkeyDisplay = Display
                Logger.Info("[指令] 已注册全局热键 " & Display)
                Return True
            End If
            If Not Silent Then Hint("这个快捷键被别的程序占用了，换一个试试", HintType.Red)
            Logger.Warn("[指令] 热键注册失败：" & Text)
            Return False
        Catch ex As Exception
            Logger.Warn("[指令] 热键注册异常：" & ex.Message)
            Return False
        End Try
    End Function

    Public Sub RegisterStudioHotkey(Owner As System.Windows.Window)
        Try
            Dim Helper As New Interop.WindowInteropHelper(Owner)
            HotkeyHandle = Helper.Handle
            StudioHook = Interop.HwndSource.FromHwnd(HotkeyHandle)
            If StudioHook Is Nothing Then
                Logger.Warn("[指令] 主窗口句柄不可用，热键未注册")
                Return
            End If
            If Not HookAdded Then
                StudioHook.AddHook(AddressOf StudioWndProc)
                HookAdded = True
            End If
            If ApplyHotkey(HotkeySetting(), True) Then Return
            Dim Candidates As String() = {"Ctrl+Alt+K", "Ctrl+Alt+M", "Alt+M", "F8"}
            For Each C In Candidates
                If ApplyHotkey(C, True) Then
                    Hint("你设置的快捷键被占用，暂时用 " & C & "；可在指令工坊里改", HintType.Blue, Log:=False)
                    Return
                End If
            Next
            Logger.Warn("[指令] 所有热键候选都被占用，热键不可用（仍可从百宝箱打开）")
        Catch ex As Exception
            Logger.Warn("[指令] 热键注册异常：" & ex.Message)
        End Try
    End Sub

    Private Function StudioWndProc(hwnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr, ByRef handled As Boolean) As IntPtr
        If msg = WM_HOTKEY AndAlso wParam.ToInt32() = HotkeyId Then
            Try
                Windows.CommandStudio.ToggleStudio()
            Catch ex As Exception
                Logger.Warn("[指令] 呼出失败：" & ex.Message)
            End Try
            handled = True
        End If
        Return IntPtr.Zero
    End Function

    ''' <summary>当前选中（或最后启动）的版本号，例如 1.21.11；识别不到就用 1.21.11。</summary>
    Public Function CurrentVersion() As String
        Try
            If McInstanceSelected IsNot Nothing AndAlso McInstanceSelected.Name <> "" Then
                Return StripLoader(McInstanceSelected.Name)
            End If
        Catch
        End Try
        Return "1.21.11"
    End Function

    ''' <summary>把 1.21.11-Fabric 这类名字还原成 1.21.11。</summary>
    Public Function StripLoader(Name As String) As String
        Dim Suffix As String() = {"-Fabric", "-Forge", "-NeoForge", "-OptiFine", "-LiteLoader", "-Quilt", "-FabricAPI"}
        For Each S As String In Suffix
            If Name.EndsWith(S, StringComparison.OrdinalIgnoreCase) Then Return Name.Substring(0, Name.Length - S.Length)
        Next
        Return Name
    End Function

    ''' <summary>比较版本号（只比较数字段），v >= Target。</summary>
    Public Function VersionAtLeast(v As String, Target As String) As Boolean
        Dim A = v.Split("."c), B = Target.Split("."c)
        For i = 0 To Math.Max(A.Length, B.Length) - 1
            Dim x = 0, y = 0
            If i < A.Length Then Integer.TryParse(A(i), x)
            If i < B.Length Then Integer.TryParse(B(i), y)
            If x > y Then Return True
            If x < y Then Return False
        Next
        Return True
    End Function

    ''' <summary>生成一条指令。Params 里放界面上的各字段值。</summary>
    Public Function BuildCommand(Id As String, Params As Dictionary(Of String, String)) As String
        Dim Target = GetP(Params, "target", "@p")
        Dim Ver = CurrentVersion()
        Select Case Id
            Case "give"
                Dim Item = RawId(GetP(Params, "item", "diamond_sword"))
                Dim Count = GetP(Params, "count", "1")
                Return "give " & Target & " minecraft:" & Item & " " & Count
            Case "effect"
                Dim Eff = RawId(GetP(Params, "effect", "speed"))
                Dim Sec = GetP(Params, "seconds", "60")
                Dim Amp = GetP(Params, "amplifier", "0")
                If VersionAtLeast(Ver, "1.13") Then
                    Return "effect give " & Target & " minecraft:" & Eff & " " & Sec & " " & Amp
                Else
                    Return "effect " & Target & " " & Eff & " " & Sec & " " & Amp
                End If
            Case "gamemode"
                Return "gamemode " & RawId(GetP(Params, "mode", "creative")) & " " & Target
            Case "difficulty"
                Return "difficulty " & RawId(GetP(Params, "difficulty", "peaceful"))
            Case "tp"
                Return "tp " & Target & " " & GetP(Params, "x", "~") & " " & GetP(Params, "y", "~") & " " & GetP(Params, "z", "~")
            Case "time"
                Return "time set " & RawId(GetP(Params, "time", "day"))
            Case "weather"
                Dim W = RawId(GetP(Params, "weather", "clear"))
                Dim D = GetP(Params, "duration", "")
                If D = "" Then Return "weather " & W
                Return "weather " & W & " " & D
            Case "gamerule"
                Return "gamerule " & RawId(GetP(Params, "rule", "keepInventory")) & " " & RawId(GetP(Params, "value", "true"))
            Case "summon"
                Dim E = RawId(GetP(Params, "entity", "zombie"))
                Return "summon minecraft:" & E & " " & GetP(Params, "x", "~") & " " & GetP(Params, "y", "~") & " " & GetP(Params, "z", "~")
            Case "locate"
                Dim Kind = RawId(GetP(Params, "kind", "structure"))
                If Kind = "biome" AndAlso Not VersionAtLeast(Ver, "1.19") Then Kind = "structure"
                Return "locate " & Kind & " " & RawId(GetP(Params, "id", "village"))
            Case Else
                Return ""
        End Select
    End Function

    Private Function GetP(Params As Dictionary(Of String, String), Key As String, DefaultValue As String) As String
        If Params Is Nothing Then Return DefaultValue
        If Params.ContainsKey(Key) AndAlso Params(Key) <> "" Then Return Params(Key)
        Return DefaultValue
    End Function

    ''' <summary>复制到剪贴板。</summary>
    Public Sub CopyCommand(Text As String)
        Try
            RunInUi(Sub() Clipboard.SetText(Text))
        Catch ex As Exception
            Logger.Warn("[指令] 复制失败：" & ex.Message)
        End Try
    End Sub

    <DllImport("user32.dll")> Private Function GetForegroundWindow() As IntPtr
    End Function
    <DllImport("user32.dll")> Private Function GetWindowThreadProcessId(hWnd As IntPtr, ByRef pid As Integer) As Integer
    End Function
    <DllImport("user32.dll")> Private Sub keybd_event(bVk As Byte, bScan As Byte, dwFlags As Integer, dwExtraInfo As UIntPtr)
    End Sub
    Private Const KEYEVENTF_KEYUP As Integer = 2

    Private Sub PressKey(Vk As Integer)
        keybd_event(CByte(Vk), 0, 0, UIntPtr.Zero)
        Threading.Thread.Sleep(30)
        keybd_event(CByte(Vk), 0, KEYEVENTF_KEYUP, UIntPtr.Zero)
        Threading.Thread.Sleep(60)
    End Sub

    ''' <summary>
    ''' 尝试把指令直接打进游戏聊天框：要求当前前台窗口属于 java/javaw 进程。
    ''' 返回是否成功（失败时调用方提示用户手动粘贴）。
    ''' </summary>
    Public Function TryPasteToGame(Text As String) As Boolean
        Try
            Dim Hwnd = GetForegroundWindow()
            If Hwnd = IntPtr.Zero Then Return False
            Dim Pid As Integer
            GetWindowThreadProcessId(Hwnd, Pid)
            Dim Proc = Diagnostics.Process.GetProcessById(Pid)
            Dim N = Proc.ProcessName.ToLowerInvariant()
            If N <> "javaw" AndAlso N <> "java" Then Return False
            RunInUi(Sub() Clipboard.SetText(Text))
            Threading.Thread.Sleep(150)
            PressKey(&H54) ' T
            PressKey(&H11) ' Ctrl
            ' Ctrl+V
            keybd_event(&H11, 0, 0, UIntPtr.Zero)
            PressKey(&H56)
            keybd_event(&H11, 0, KEYEVENTF_KEYUP, UIntPtr.Zero)
            Threading.Thread.Sleep(120)
            PressKey(&HD) ' Enter
            Return True
        Catch ex As Exception
            Logger.Warn("[指令] 自动输入失败：" & ex.Message)
            Return False
        End Try
    End Function

End Module
