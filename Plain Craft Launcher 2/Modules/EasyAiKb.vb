'小白版：答疑用的内置资料库（检索增强），外置为 rules\ai_kb.json，可自行增改
Imports System.Collections.Generic
Imports System.IO
Imports System.Text
Imports Newtonsoft.Json.Linq

Public Module EasyAiKb

    Public Class KbEntry
        Public Property Id As String
        Public Property Title As String
        Public Property Keywords As String()
        Public Property Text As String
    End Class

    Public KbFolder As String = Paths.Base & "rules\"
    Public KbFilePath As String = Paths.Base & "rules\ai_kb.json"

    Private Loaded As List(Of KbEntry)

    Public Function AllEntries() As List(Of KbEntry)
        If Loaded Is Nothing Then ReloadKb()
        Return Loaded
    End Function

    Public Function KbSource() As String
        If IO.File.Exists(KbFilePath) Then Return "外置" Else Return "内置"
    End Function

    Public Sub EnsureKbFile()
        Try
            If IO.File.Exists(KbFilePath) Then Return
            If Not IO.Directory.Exists(KbFolder) Then IO.Directory.CreateDirectory(KbFolder)
            IO.File.WriteAllText(KbFilePath, BuildJson(), New UTF8Encoding(True))
        Catch ex As Exception
            Logger.Warn(ex, "生成 AI 资料库失败")
        End Try
    End Sub

    Public Sub ReloadKb()
        EnsureKbFile()
        Try
            If IO.File.Exists(KbFilePath) Then
                Dim Json As JObject = JObject.Parse(IO.File.ReadAllText(KbFilePath, Encoding.UTF8))
                Dim Arr As JArray = TryCast(Json("entries"), JArray)
                If Arr IsNot Nothing AndAlso Arr.Count > 0 Then
                    Dim List As New List(Of KbEntry)
                    For Each Item As JToken In Arr
                        Dim Entry As New KbEntry With {
                            .Id = Item("id")?.ToString(),
                            .Title = Item("title")?.ToString(),
                            .Text = NormalizeAnswer(Item("text")?.ToString())
                        }
                        Dim Ks As JArray = TryCast(Item("keywords"), JArray)
                        If Ks IsNot Nothing Then
                            Dim Keys As New List(Of String)
                            For Each K In Ks
                                Keys.Add(K.ToString())
                            Next
                            Entry.Keywords = Keys.ToArray()
                        Else
                            Entry.Keywords = New String() {}
                        End If
                        If Entry.Title <> "" AndAlso Entry.Text <> "" Then List.Add(Entry)
                    Next
                    If List.Count > 0 Then
                        Loaded = List
                        Return
                    End If
                End If
            End If
        Catch ex As Exception
            Logger.Warn(ex, "外置 AI 资料库读取失败，改用内置")
        End Try
        Loaded = BuildAllEntries()
    End Sub

    Public Function KbCount() As Integer
        Return AllEntries().Count
    End Function

    ''' <summary> 关键词 + 二元组打分，返回最相关的几条（阈值内的）。 </summary>
    Public Function SearchKb(Question As String, Optional MaxCount As Integer = 3) As List(Of KbEntry)
        Dim Result As New List(Of KbEntry)
        If Question Is Nothing Then Return Result
        Dim Q = Normalize(Question)
        If Q.Length < 2 Then Return Result
        Dim Scored As New List(Of KeyValuePair(Of Integer, KbEntry))
        For Each Entry In AllEntries()
            Dim Score As Integer = 0
            Dim BestKeyword As Integer = 0
            For Each K In Entry.Keywords
                Dim Kn = Normalize(K)
                If Kn.Length >= 2 AndAlso Q.Contains(Kn) Then
                    Score += 4
                    BestKeyword = Math.Max(BestKeyword, Kn.Length)
                End If
            Next
            Dim Bigrams = MakeBigrams(Q)
            Dim Hit As Integer = 0
            Dim Corpus = Normalize(Entry.Title & " " & String.Join(" ", Entry.Keywords) & " " & Entry.Text)
            For Each B In Bigrams
                If Corpus.Contains(B) Then Hit += 1
            Next
            Score += Hit
            If Score >= 4 AndAlso (BestKeyword >= 2 OrElse Hit >= 2) Then
                Scored.Add(New KeyValuePair(Of Integer, KbEntry)(Score, Entry))
            End If
        Next
        Result = Scored.OrderByDescending(Function(P) P.Key).Take(MaxCount).Select(Function(P) P.Value).ToList()
        Return Result
    End Function

    Public Function BuildContext(Hits As List(Of KbEntry)) As String
        Dim Sb As New StringBuilder()
        For i = 0 To Hits.Count - 1
            Sb.AppendLine("【资料 " & (i + 1) & "：" & Hits(i).Title & "】")
            Sb.AppendLine(Hits(i).Text)
            Sb.AppendLine()
        Next
        Return Sb.ToString().Trim()
    End Function

    Private Function Normalize(Text As String) As String
        If String.IsNullOrEmpty(Text) Then Return ""
        Dim Sb As New StringBuilder()
        For Each C As Char In Text.ToLowerInvariant()
            If Char.IsLetterOrDigit(C) OrElse AscW(C) > 127 Then Sb.Append(C)
        Next
        Return Sb.ToString()
    End Function

    Private Function MakeBigrams(Text As String) As List(Of String)
        Dim Result As New List(Of String)
        For i = 0 To Text.Length - 2
            Result.Add(Text.Substring(i, 2))
        Next
        Return Result
    End Function

    Private Function NormalizeAnswer(Text As String) As String
        If Text Is Nothing Then Return ""
        Return Text.Replace("\r\n", vbCrLf).Replace("\n", vbCrLf)
    End Function

    Public Function ExportJson() As String
        Return BuildJson()
    End Function

    Private Function BuildJson() As String
        Dim Arr As New JArray()
        For Each Entry In BuildAllEntries()
            Dim Item As New JObject()
            Item("id") = Entry.Id
            Item("title") = Entry.Title
            Item("keywords") = New JArray(Entry.Keywords)
            Item("text") = Entry.Text.Replace(vbCrLf, "\n")
            Arr.Add(Item)
        Next
        Dim Root As New JObject()
        Root("说明") = "AI 答疑的检索资料库：keywords 命中或正文相近会被检索到；text 里用 \n 换行。"
        Root("entries") = Arr
        Return Root.ToString()
    End Function

    Private Function BuildAllEntries() As List(Of KbEntry)
        Dim L As New List(Of KbEntry)
        Add(L, "install", "第一次装游戏（一键安装）",
            New String() {"怎么装游戏", "下载游戏", "安装游戏", "第一次", "一键安装", "开始安装"},
            "下载 → 一键安装。" & vbCrLf &
            "1. 选「玩原版」或「加模组」（加模组再选 Fabric（推荐）或 Forge）。" & vbCrLf &
            "2. 游戏版本默认选最新正式版，想装老版本（比如 1.21.11）在上面下拉框里换。" & vbCrLf &
            "3. 点「开始安装」，等进度走完，按钮会变成「启动游戏」。" & vbCrLf &
            "同一个版本装一次就够，以后直接在「启动」页点「启动游戏」。")
        Add(L, "loader", "加模组选 Fabric 还是 Forge",
            New String() {"fabric", "forge", "加载器", "加模组", "选哪个"},
            "新 Mod 大多用 Fabric，启动快、更新快，第一次玩模组建议 Fabric。" & vbCrLf &
            "整合包和老牌大型 Mod 常用 Forge。" & vbCrLf &
            "一个版本只能选一个加载器；装错了 Mod 不会生效，重装一个对应加载器的版本即可。")
        Add(L, "optimize", "装完游戏装优化 Mod",
            New String() {"优化mod", "sodium", "锂", "钠", "fps", "卡顿", "更流畅"},
            "一键安装完、并且选的是 Fabric 时，下面会出现「顺手装点优化 Mod（推荐）」：" & vbCrLf &
            "Sodium（钠）提高帧数、Lithium（锂）减少卡顿、Fabric API 是底座。" & vbCrLf &
            "点「一键装好」即可，只影响你自己的客户端，不影响联机，也不改玩法。")
        Add(L, "shader", "开光影",
            New String() {"光影", "shader", "iris", "optifine", "画质", "好看", "光影装不上", "光影不兼容", "开不了光影", "这个版本还不行"},
            "一键安装完点「开光影」，会装 Iris + Sodium + 光影包（Complementary Reimagined 或 BSL）。" & vbCrLf &
            "光影对显卡要求高：普通办公本、老笔记本、没有独立显卡的电脑不要装，容易卡顿甚至卡死。" & vbCrLf &
            "如果界面提示「这个版本还不行」，说明这个游戏版本的 Iris 还没适配：换 1.21.11 这类版本，或先不装光影。")
        Add(L, "launch", "启动游戏与登录方式",
            New String() {"启动游戏", "怎么开始玩", "离线", "登录", "正版"},
            "「启动」页上方选「正版」或「离线」：" & vbCrLf &
            "· 正版：点「正版」后按弹窗提示，在网页输入 8 位代码登录（有正版账号才用）。" & vbCrLf &
            "· 离线：点「离线」，输入一个游戏用户名即可，不需要密码，也不能进正版服务器。" & vbCrLf &
            "然后点大按钮「启动游戏」。第一次启动会稍慢，属正常。")
        Add(L, "mslogin", "正版登录代码过期 / 网页打不开",
            New String() {"登录代码", "代码过期", "microsoft.com/link", "登录网页", "设备码"},
            "登录弹窗里的 8 位代码约 15 分钟有效：" & vbCrLf &
            "· 网页打不开：多半是网络问题，开加速器或换网络再试，也可以手机打开 microsoft.com/link 输入代码。" & vbCrLf &
            "· 提示代码错误/过期：关掉弹窗，重新点「正版」生成新代码。" & vbCrLf &
            "· 登录成功但没有游戏：这个微软账号没买 Minecraft，需要先购买。")
        Add(L, "memory", "内存给多少",
            New String() {"内存", "ram", "卡", "分配", "设置内存"},
            "设置 → 启动 → 内存分配：保持「自动配置」就行，启动器会按电脑内存给出合适值。" & vbCrLf &
            "装大型整合包卡顿时，再手动调大一点（一般 4~8 GB），不要超过物理内存的一半。")
        Add(L, "java", "Java 要不要自己装",
            new String() {"java", "jdk", "jre", "环境"},
            "一般不用管：启动器会自动查找可用的 Java；找不到时会提示并可以自动下载。" & vbCrLf &
            "如果启动时提示 Java 版本不对，点提示里的自动下载即可，不要自己乱装多个版本。")
        Add(L, "indie", "版本隔离是什么",
            New String() {"版本隔离", "隔离", "mods目录", "存档混在一起"},
            "版本隔离让每个版本有自己的 mods、存档、设置，互不影响。" & vbCrLf &
            "设置 → 启动 → 默认版本隔离，建议保持开启；一键安装新建的版本会自动隔离。")
        Add(L, "saves", "存档在哪 / 怎么备份",
            New String() {"存档", "备份", "saves", "world"},
            "存档在游戏文件夹里（版本隔离时是 versions\\版本名\\saves）。" & vbCrLf &
            "最省事：设置 → 其他 → 百宝箱 → 「备份存档到桌面」，会自动打成 zip。" & vbCrLf &
            "要恢复时，把压缩包里的 saves 文件夹复制回游戏目录即可。")
        Add(L, "modsdir", "Mod 装在哪里",
            New String() {"mod放哪", "mods文件夹", "装mod", "模组位置"},
            "一键安装的 Mod 会自动放进当前版本目录：" & vbCrLf &
            "· 开了版本隔离：versions\\版本名\\mods" & vbCrLf &
            "· 没开：.minecraft\\mods" & vbCrLf &
            "手动放的话，把 .jar 拖进这个文件夹即可，注意版本和加载器要对得上。")
        Add(L, "modnotwork", "装了 Mod 没效果",
            new String() {"mod没效果", "mod不生效", "模组没用", "装了没反应"},
            "先看三件事：" & vbCrLf &
            "1. 启动的是不是装 Mod 的那个版本（启动页看版本名）。" & vbCrLf &
            "2. Mod 和加载器是否匹配：Fabric 的版本只能放 Fabric Mod，Forge 同理。" & vbCrLf &
            "3. 游戏版本是否对得上：1.21.11 的 Mod 不能放进 1.20.1。" & vbCrLf &
            "另外很多 Mod 需要前置（如 Fabric API），一键安装会自动补，手动装要自己放。")
        Add(L, "errorhelp", "遇到报错怎么办",
            New String() {"报错", "错误", "崩了", "失败", "求助", "诊断包"},
            "报错弹窗里：点「问 AI」可以先问内置助手；点「我要求助」会把完整报错复制到剪贴板，并在桌面生成诊断包。" & vbCrLf &
            "把这两样发给帮你的人即可。也可以点「显示详细信息」看完整堆栈，或「复制文字」自己保存。")
        Add(L, "antivirus", "启动器打不开 / 被杀软拦",
            new String() {"打不开", "杀毒", "360", "火绒", "windows defender", "拦截"},
            "启动器是个人作品、没有买数字签名，容易被 360/火绒/Defender 误报。" & vbCrLf &
            "1. 把启动器文件夹加入杀软白名单/信任。" & vbCrLf &
            "2. 从压缩包重新解压一份，别放在 C:\\Program Files 这类受保护目录。" & vbCrLf &
            "3. 右键 exe → 属性 → 解除锁定（如果有）。")
        Add(L, "crash", "游戏闪退",
            new String() {"闪退", "崩溃", "进不去", "黑屏", "崩服"},
            "先做两件事：把内存调回「自动配置」；暂时关掉光影和优化 Mod 再启动，确认是不是它们导致。" & vbCrLf &
            "还是闪退就点「我要求助」生成诊断包，里面有崩溃日志，能直接看出原因。" & vbCrLf &
            "常见原因：Java 版本不对、Mod 冲突、显卡驱动太旧、内存不够。")
        Add(L, "version", "游戏版本怎么选",
            new String() {"版本", "26.3", "1.21.11", "选版本", "最新版"},
            "默认选最新正式版（例如 26.3）。想装 Mod/光影时，优先选生态成熟的版本（如 1.21.11），兼容性更好。" & vbCrLf &
            "老版本可以在版本下拉框里找；装过的版本会出现在启动页的「版本选择」里。")
        Add(L, "clean", "清理日志/磁盘空间",
            New String() {"清理", "空间", "磁盘", "日志", "c盘满"},
            "设置 → 其他 → 百宝箱 →「清理日志」：只删日志和崩溃报告，不动存档和 Mod。" & vbCrLf &
            "游戏本体很大，想省空间可以在启动页 → 版本选择里删掉不玩的版本。")
        Add(L, "toolbox", "百宝箱能做什么",
            New String() {"百宝箱", "工具", "清理内存", "诊断包"},
            "设置 → 其他 → 百宝箱：" & vbCrLf &
            "打开游戏文件夹、备份存档到桌面、清理日志、导出诊断包、清理内存、AI 答疑、指令工坊、新手教程。")
        Add(L, "commands", "游戏内指令",
            New String() {"指令", "命令", "give", "tp", "作弊"},
            "百宝箱 →「指令工坊」：按 Ctrl+Alt+K 可随时呼出，按当前版本生成给物品/药水/传送等指令，点「复制指令」进游戏按 T 粘贴。" & vbCrLf &
            "需要存档开启「允许作弊」，否则指令会被拒绝。")
        Add(L, "style", "界面风格",
            New String() {"风格", "主题", "windows", "ios", "玻璃", "ui"},
            "设置 → 个性化 →「界面风格」：默认 / Windows 11 / iOS 玻璃，切换立即生效并记住。")
        Add(L, "multiplayer", "和朋友联机",
            New String() {"联机", "一起玩", "服务器", "多人"},
            "启动器不自建联机服务。正版可以进正版服务器；和朋友玩可以用第三方联机工具（如樱花互联）开房间，再在游戏里「多人游戏 → 直接连接」填地址。" & vbCrLf &
            "注意：双方游戏版本和 Mod 要一致。")
        Add(L, "slow", "下载慢 / 卡住",
            New String() {"下载慢", "卡住", "没速度", "下载失败", "镜像"},
            "设置 → 其他 → 下载：文件下载源可选「优先官方源，加载缓慢时换用镜像源」。" & vbCrLf &
            "镜像偶尔不可用，换回官方源再试；大文件下载时不要同时开迅雷/网盘等占带宽的程序。")
        Add(L, "aihelp", "AI 答疑能问什么",
            New String() {"ai", "答疑", "小模型", "怎么用ai"},
            "AI 答疑完全在本机运行，不联网（首次需下载模型）。" & vbCrLf &
            "常见报错会先用内置规则/资料直接回答，不用等模型；其它问题交给小模型。" & vbCrLf &
            "游戏运行时它会自动退出，不抢内存。")
        Return L
    End Function

    Private Sub Add(L As List(Of KbEntry), Id As String, Title As String, Keywords As String(), Text As String)
        L.Add(New KbEntry With {.Id = Id, .Title = Title, .Keywords = Keywords, .Text = Text})
    End Sub

End Module
