Imports System.IO
Imports Newtonsoft.Json.Linq

''' <summary>
''' 一键安装 Mod 及其前置依赖：只下缺的，已装过的跳过。
''' </summary>
Public Module EasyModInstall

    Private Const RecordFileName As String = ".pcl-installed.json"
    Private Const MaxDepth As Integer = 3

    ''' <summary>
    ''' 资源详情页点条目时调用。
    ''' </summary>
    Public Sub InstallOneClick(Project As ResourceProject, File As ResourceVersion)
        Try
            Dim Inst = McInstanceSelected
            If Inst Is Nothing Then
                Hint("请先在「启动」页选一个游戏版本，再来这里点安装。", HintType.Blue)
                Return
            End If
            If Not Inst.IsLoaded Then Inst.Load()

            Dim VanillaName As String = Inst.Version.VanillaName
            If File.GameVersions.Count > 0 AndAlso Not File.GameVersions.Any(Function(v) v = VanillaName) Then
                Dim Nearest As String = ""
                For Each Candidate As String In File.GameVersions
                    If Nearest = "" OrElse CompareVersion(Candidate, Nearest) > 0 Then Nearest = Candidate
                Next
                If MyMsgBox("「" & Project.TranslatedName & "」没有 " & VanillaName & " 的版本。" & vbCrLf & vbCrLf &
                            "这个文件是给 " & Nearest & " 的（也可以选别的版本的文件）。" & vbCrLf &
                            "装到 " & VanillaName & " 上可能崩，或者游戏根本不加载它。" & vbCrLf & vbCrLf &
                            "仍然要装吗？", "版本对不上", "取消", "仍然安装", IsWarn:=True) <> 2 Then
                    Return
                End If
            End If
            Dim LoaderOk As Boolean = File.ModLoaders = ModLoaders.None OrElse File.ModLoaders.Flags.Intersect(Inst.Version.ModLoaders.Flags).Any
            If Not LoaderOk Then
                Hint("这个 Mod 的加载器和当前版本对不上，比如 Fabric 的 Mod 放进了 Forge 整合包。", HintType.Blue)
                Return
            End If

            Dim WarnText As String = CheckConflicts(Inst.PathIndie & "mods\", Project, File)
            If WarnText <> "" Then
                Logger.Info("[Mod安装] 发现可能冲突：" & WarnText.Replace(vbCrLf, " / "))
                If MyMsgBox("装「" & Project.TranslatedName & "」之前，发现这些问题：" & vbCrLf & vbCrLf & WarnText & vbCrLf & "不处理的话，游戏可能会崩、或者两个 Mod 都失效。建议先到 Mod 文件夹里删掉旧的再装。" & vbCrLf & vbCrLf & "仍然要装吗？", "可能不兼容", "取消", "仍然安装", IsWarn:=True) <> 2 Then
                    Return
                End If
            End If

            Hint($"正在检查「{Project.TranslatedName}」的前置……")
            RunInNewThread(
                Sub()
                    Try
                        Dim ModsFolder As String = Inst.PathIndie & "mods\"
                        DirectoryUtils.Create(ModsFolder)
                        Dim Records = LoadRecords(ModsFolder)
                        Dim Plan As New List(Of NetFile)
                        Dim Added As New List(Of KeyValuePair(Of String, String))
                        Dim Missing As New List(Of String)
                        AddFile(Plan, Added, File, ModsFolder, Records, Project.Id)
                        CollectDependencies(File, Project.Platform, ModsFolder, Records, Plan, Added, Missing, 0)
                        If Plan.Count = 0 Then
                            RunInUi(
                                Sub()
                                    If Missing.Count > 0 Then
                                        ShowMissing(Missing, Project.TranslatedName)
                                    Else
                                        Hint("这个 Mod 和它的前置都已经装好了，不用再下。", HintType.Green)
                                    End If
                                End Sub)
                            Return
                        End If
                        RunInUi(Sub() StartDownload(Plan, Added, Missing, ModsFolder, Records, Project.TranslatedName))
                    Catch ex As Exception
                        Logger.Error(ex, "一键安装 Mod 失败")
                        RunInUi(Sub() Hint("检查前置时出错：" & ex.Message, HintType.Red))
                    End Try
                End Sub)
        Catch ex As Exception
            Logger.Error(ex, "一键安装 Mod 失败")
        End Try
    End Sub

    ''' <summary>
    ''' 递归收集前置。
    ''' </summary>
    Private Sub CollectDependencies(File As ResourceVersion, Platform As ResourcePlatforms, ModsFolder As String,
                                    Records As JObject, Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)),
                                    Missing As List(Of String), Depth As Integer)
        If Depth >= MaxDepth OrElse File.Dependencies.Count = 0 Then Return
        For Each DepId In File.Dependencies
            If Records.ContainsKey(DepId) Then
                Logger.Info($"[Mod安装] 前置已装过，跳过：{DepId}")
                Continue For
            End If
            Dim DepProject As ResourceProject = Nothing
            Dim ProjectQueryFailed As Boolean = False
            Try
                DepProject = ResourceProject.FromProjectId(DepId, Platform)
            Catch ex As Exception
                Logger.Warn(ex, $"获取前置 {DepId} 的项目信息失败")
                ProjectQueryFailed = True
            End Try
            If DepProject Is Nothing Then
                Logger.Warn($"找不到前置项目 {DepId}，跳过")
                If ProjectQueryFailed Then
                    Missing.Add($"项目 {DepId}（网络查询失败，稍后重试）")
                Else
                    Missing.Add($"项目 {DepId}（查不到，可能已下架或在另一个平台）")
                End If
                Continue For
            End If
            Dim DepVersions As List(Of ResourceVersion) = Nothing
            Dim VersionsQueryFailed As Boolean = False
            Try
                DepVersions = ResourceVersion.FromProjectId(DepId, Platform, LoadDependencies:=False)
            Catch ex As Exception
                Logger.Warn(ex, $"获取前置 {DepId} 的版本列表失败")
                VersionsQueryFailed = True
            End Try
            Dim DepFile = PickVersion(DepVersions)
            If DepFile Is Nothing Then
                Logger.Warn($"前置「{DepProject.TranslatedName}」没有适合当前游戏版本的版本，跳过")
                If VersionsQueryFailed Then
                    Missing.Add($"{DepProject.TranslatedName}（版本列表查询失败，稍后重试）")
                Else
                    Missing.Add($"{DepProject.TranslatedName}（没有 {McInstanceSelected.Version.VanillaName} 的版本）")
                End If
                Continue For
            End If
            AddFile(Plan, Added, DepFile, ModsFolder, Records, DepProject.Id)
            CollectDependencies(DepFile, Platform, ModsFolder, Records, Plan, Added, Missing, Depth + 1)
        Next
    End Sub

    ''' <summary>
    ''' 挑选与当前游戏版本最匹配的版本（优先正式版、最新）。
    ''' </summary>
    Private Function PickVersion(Versions As List(Of ResourceVersion)) As ResourceVersion
        If Versions Is Nothing OrElse Versions.Count = 0 Then Return Nothing
        Dim Inst = McInstanceSelected
        If Inst Is Nothing Then Return Nothing
        Dim VanillaName As String = Inst.Version.VanillaName
        Dim Candidates = Versions.Where(
            Function(v)
                Dim VersionOk As Boolean = v.GameVersions.Count = 0 OrElse v.GameVersions.Any(Function(g) g = VanillaName)
                Dim LoaderOk As Boolean = v.ModLoaders = ModLoaders.None OrElse v.ModLoaders.Flags.Intersect(Inst.Version.ModLoaders.Flags).Any
                Return VersionOk AndAlso LoaderOk
            End Function).ToList()
        If Candidates.Count = 0 Then Return Nothing
        Return Candidates.OrderByDescending(Function(v) If(v.ReleaseType = ResourceVersion.ReleaseTypes.Release, 1, 0)).ThenByDescending(Function(v) v.ReleaseDate).First()
    End Function

    ''' <summary>
    ''' 把一个文件加入下载清单（已装则跳过）。
    ''' </summary>
    Private Sub AddFile(Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)), File As ResourceVersion,
                        ModsFolder As String, Records As JObject, ProjectId As String)
        If Records.ContainsKey(ProjectId) Then
            Dim RecordedName As String = Records(ProjectId).ToString()
            If RecordedName <> "" AndAlso FileUtils.Exists(ModsFolder & RecordedName) Then
                Logger.Info($"[Mod安装] 已装过，跳过：{ProjectId}")
                Return
            End If
            Logger.Info($"[Mod安装] 记录里说装过，但文件不在了，重新装：{ProjectId}")
            Records.Remove(ProjectId)
        End If
        Dim Target As String = ModsFolder & File.FileName
        If FileUtils.Exists(Target) Then
            Logger.Info($"[Mod安装] 目标文件已存在，跳过：{File.FileName}")
            Added.Add(New KeyValuePair(Of String, String)(ProjectId, File.FileName))
            Return
        End If
        For Each Existing In Plan
            If IO.Path.GetFileName(Existing.LocalPath) = File.FileName Then Return
        Next
        Plan.Add(File.ToNetFile(ModsFolder))
        Added.Add(New KeyValuePair(Of String, String)(ProjectId, File.FileName))
    End Sub

    Private Sub StartDownload(Plan As List(Of NetFile), Added As List(Of KeyValuePair(Of String, String)),
                              Missing As List(Of String), ModsFolder As String, Records As JObject, ProjectName As String)
        Dim Names = Added.Select(Function(k) k.Value).ToList()
        Dim DownloadTask As New LoaderDownload($"下载 Mod 与前置（{Plan.Count} 个文件）", Plan) With {.ProgressWeight = 10, .Block = True}
        Dim Loader As New LoaderCombo(Of String)(DownloadTask.Name, {DownloadTask})
        AddHandler Loader.OnStateChangedUi,
            Sub(MyLoader As LoaderBase, NewState As LoadState, OldState As LoadState)
                Select Case NewState
                    Case LoadState.Finished
                        Try
                            For Each Pair In Added
                                Records(Pair.Key) = Pair.Value
                            Next
                            FileUtils.Write(ModsFolder & RecordFileName, Records.ToString())
                        Catch ex As Exception
                            Logger.Error(ex, "记录已安装 Mod 失败")
                        End Try
                        Hint($"装好了：{Names.Join("、")}。进游戏就能用。", HintType.Green)
                        If Missing.Count > 0 Then ShowMissing(Missing, ProjectName)
                    Case LoadState.Failed
                        Hint("下载失败：" & MyLoader.Error.GetDisplay(False) & "，多半是网络连不上 Modrinth。", HintType.Red)
                End Select
            End Sub
        Loader.Start()
        LoaderTaskbarAdd(Loader)
        FrmMain.PageChange(FormMain.PageType.TaskManager)
    End Sub

    ''' <summary>
    ''' 列出没找到/没装成的前置。
    ''' </summary>
    Private Sub ShowMissing(Missing As List(Of String), ProjectName As String)
        Try
            Dim Lines As New List(Of String)
            Lines.Add($"「{ProjectName}」有 {Missing.Count} 个前置没装上：")
            Lines.Add("")
            For Each Item In Missing
                Lines.Add("· " & Item)
            Next
            Lines.Add("")
            Lines.Add("可以到对应前置的 Mod 详情页手动装，或者换一个支持当前游戏版本的版本。")
            Logger.Warn($"前置未装齐：{Missing.Join("；")}")
            MyMsgBox(Lines.Join(vbCrLf), "前置没找到", "知道了")
        Catch ex As Exception
            Logger.Error(ex, "显示前置缺失提示失败")
        End Try
    End Sub

    ''' <summary>
    ''' 下载前检查：已装 Mod 里有没有同名（不同版本）、或声明了与本 Mod 冲突的。
    ''' 返回空字符串表示没发现问题。
    ''' </summary>
    Private Function CheckConflicts(ModsFolder As String, Project As ResourceProject, Target As ResourceVersion) As String
        Dim Result As New Text.StringBuilder
        If Project Is Nothing OrElse String.IsNullOrEmpty(Project.Slug) Then Return ""
        Dim NewId As String = Project.Slug.ToLowerInvariant()
        Dim HasOptifine As Boolean = False
        If Not IO.Directory.Exists(ModsFolder) Then Return ""
        For Each Jar As String In IO.Directory.GetFiles(ModsFolder, "*.jar")
            Dim FileName As String = IO.Path.GetFileName(Jar)
            Dim Id As String = ""
            Dim Breaks As String = ""
            Try
                Using Zip = IO.Compression.ZipFile.OpenRead(Jar)
                    Dim Entry = Zip.GetEntry("fabric.mod.json")
                    If Entry IsNot Nothing Then
                        Dim Json As JObject = JObject.Parse(New IO.StreamReader(Entry.Open).ReadToEnd())
                        Id = If(Json.Value(Of String)("id"), "").ToLowerInvariant()
                        Dim BreakObj = Json("breaks")
                        If BreakObj IsNot Nothing AndAlso BreakObj(NewId) IsNot Nothing Then
                            Dim Range As String = BreakObj(NewId).ToString()
                            If Target Is Nothing OrElse String.IsNullOrEmpty(Target.Version) OrElse VersionSatisfies(Target.Version, Range) Then
                                Breaks = Range
                            End If
                        End If
                    Else
                        Dim ForgeEntry = Zip.GetEntry("META-INF/mods.toml")
                        If ForgeEntry IsNot Nothing Then
                            Dim Txt As String = New IO.StreamReader(ForgeEntry.Open).ReadToEnd()
                            Dim M = Text.RegularExpressions.Regex.Match(Txt, "modId\s*=\s*""([^""]+)""")
                            If M.Success Then Id = M.Groups(1).Value.ToLowerInvariant()
                        End If
                    End If
                End Using
            Catch ex As Exception
                Logger.Warn(ex, "读取 Mod 信息失败：" & FileName)
            End Try
            If Id = "" Then Id = FileName.ToLowerInvariant()
            If FileName.ToLowerInvariant().Contains("optifine") Then HasOptifine = True
            Dim SameAsTarget As Boolean = Target IsNot Nothing AndAlso Not String.IsNullOrEmpty(Target.FileName) AndAlso String.Equals(FileName, Target.FileName, StringComparison.OrdinalIgnoreCase)
            If SameAsTarget Then Continue For
            If Id = NewId OrElse FileName.ToLowerInvariant().StartsWith(NewId & "-") Then
                Result.AppendLine("· 已经装了同款（" & FileName & "），再装一份不同版本可能让游戏起不来，建议先删旧的。")
            ElseIf Breaks <> "" Then
                Result.AppendLine("· 已装的「" & FileName & "」声明了和新 Mod 冲突（" & Id & " breaks " & NewId & " " & Breaks & "）。")
            End If
        Next
        If HasOptifine AndAlso {"sodium", "iris", "embeddium", "rubidium", "oculus"}.Contains(NewId) Then
            Result.AppendLine("· 已经装了 OptiFine；OptiFine 和 Sodium / Iris 这类优化、光影 Mod 不能一起用。")
        End If
        Return Result.ToString().TrimEnd()
    End Function

    Private Function VersionNumbers(Version As String) As Integer()
        Dim Clean As String = Version
        Dim Plus = Clean.IndexOf("+"c)
        If Plus > 0 Then Clean = Clean.Substring(0, Plus)
        Dim Dash = Clean.IndexOf("-"c)
        If Dash > 0 Then Clean = Clean.Substring(0, Dash)
        Dim Parts = Clean.Split("."c)
        Dim List As New List(Of Integer)
        For Each Part In Parts
            Dim N As Integer = 0
            If Integer.TryParse(Part.Trim(), N) Then List.Add(N) Else List.Add(0)
        Next
        Return List.ToArray()
    End Function

    Private Function CompareVersion(Left As String, Right As String) As Integer
        Dim A = VersionNumbers(Left), B = VersionNumbers(Right)
        Dim Length As Integer = Math.Max(A.Length, B.Length)
        For I As Integer = 0 To Length - 1
            Dim X As Integer = If(I < A.Length, A(I), 0)
            Dim Y As Integer = If(I < B.Length, B(I), 0)
            If X <> Y Then Return X.CompareTo(Y)
        Next
        Return 0
    End Function

    Private Function VersionSatisfies(Version As String, Constraint As String) As Boolean
        Dim Text As String = Constraint.Trim()
        If Text = "" OrElse Text = "*" Then Return True
        Text = Text.Replace("[", " ").Replace("]", " ").Replace("(", " ").Replace(")", " ").Replace(",", " ")
        For Each Piece As String In Text.Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
            Dim Op As String = "="
            Dim Value As String = Piece
            For Each Candidate As String In {"<=", ">=", "<", ">", "=", "~", "^"}
                If Piece.StartsWith(Candidate) Then
                    Op = Candidate
                    Value = Piece.Substring(Candidate.Length)
                    Exit For
                End If
            Next
            If Value.EndsWith(".x") OrElse Value.EndsWith(".*") Then Value = Value.Substring(0, Value.Length - 2)
            Dim Cmp As Integer = CompareVersion(Version, Value)
            Select Case Op
                Case "<=" : If Cmp > 0 Then Return False
                Case "<" : If Cmp >= 0 Then Return False
                Case ">=" : If Cmp < 0 Then Return False
                Case ">" : If Cmp <= 0 Then Return False
                Case "~", "^" : If Cmp < 0 OrElse VersionNumbers(Version)(0) <> VersionNumbers(Value)(0) Then Return False
                Case Else : If Cmp <> 0 Then Return False
            End Select
        Next
        Return True
    End Function

    Private Function LoadRecords(ModsFolder As String) As JObject
        Dim Path As String = ModsFolder & RecordFileName
        If Not FileUtils.Exists(Path) Then Return New JObject()
        Try
            Return JObject.Parse(IO.File.ReadAllText(Path))
        Catch ex As Exception
            Logger.Warn(ex, "读取已安装 Mod 记录失败，按未安装处理")
            Return New JObject()
        End Try
    End Function

End Module
