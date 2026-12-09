Imports System.Diagnostics
Imports System.IO
Imports System.Linq
Imports System.IO.Compression
Imports System.Net.Http
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

''' <summary>
''' 一键汉化：扫描版本 Mod 里的 en_us 语言文件，用大模型翻译成简体中文，打包成资源包并自动启用。
''' </summary>
Public Module EasyL10n

    Public Class L10nReport
        Public Jars As Integer
        Public Keys As Integer
        Public Newly As Integer
        Public FromCache As Integer
        Public Failed As Integer
        Public PackPath As String
        Public Seconds As Double
    End Class

    Private ReadOnly LangRegex As New Regex("^assets/([^/]+)/lang/(en_us|en_gb)\.json$", RegexOptions.IgnoreCase)
    Private ReadOnly CjkRegex As New Regex("[\u4e00-\u9fff]")

    Public Function CachePath() As String
        Return PathPure.Value & "l10n_cache.json"
    End Function

    Public Function PackFormatFor(Name As String) As Integer
        Dim m = Regex.Match(If(Name, ""), "1\.(\d+)(?:\.(\d+))?")
        If Not m.Success Then Return 81
        Dim minor = Integer.Parse(m.Groups(1).Value)
        Dim patch = If(m.Groups(2).Success, Integer.Parse(m.Groups(2).Value), 0)
        Select Case minor
            Case Is <= 16 : Return If(minor = 16 AndAlso patch >= 5, 6, 5)
            Case 17 : Return 7
            Case 18 : Return If(patch >= 2, 9, 8)
            Case 19 : Return If(patch >= 4, 13, If(patch >= 3, 12, If(patch >= 1, 11, 10)))
            Case 20
                If patch >= 6 Then Return 41
                If patch >= 5 Then Return 32
                If patch >= 3 Then Return 22
                If patch >= 2 Then Return 18
                Return 15
            Case 21
                If patch >= 8 Then Return 81
                If patch >= 7 Then Return 80
                If patch >= 6 Then Return 71
                If patch >= 5 Then Return 63
                If patch >= 4 Then Return 55
                If patch >= 2 Then Return 48
                Return 45
            Case Else : Return 81
        End Select
    End Function

    Public Function RunL10n(Instance As McInstance, Engine As Integer, ApiBase As String, ApiKey As String, Model As String, Workers As Integer, Progress As Action(Of String)) As L10nReport
        Dim sw = Stopwatch.StartNew()
        Dim rep As New L10nReport
        Dim modsDir = Instance.PathIndie & "mods"
        Dim jars As String() = If(IO.Directory.Exists(modsDir), IO.Directory.GetFiles(modsDir, "*.jar", SearchOption.TopDirectoryOnly), New String() {})
        rep.Jars = jars.Length
        If jars.Length = 0 Then Throw New Exception("这个版本的 mods 文件夹里没有 Mod（" & modsDir & "）。")
        Progress?.Invoke("正在扫描 " & jars.Length & " 个 Mod……")

        Dim enDict As New Dictionary(Of String, Dictionary(Of String, String))(StringComparer.OrdinalIgnoreCase)
        Dim zhDict As New Dictionary(Of String, Dictionary(Of String, String))(StringComparer.OrdinalIgnoreCase)
        For Each jar In jars
            Try
                Using z = ZipFile.OpenRead(jar)
                    For Each e In z.Entries
                        Dim mm = LangRegex.Match(e.FullName)
                        If Not mm.Success Then Continue For
                        Dim ns = mm.Groups(1).Value.ToLowerInvariant()
                        Dim isZh = e.FullName.ToLowerInvariant().EndsWith("/zh_cn.json")
                        Dim one = ReadLang(e)
                        If one Is Nothing Then Continue For
                        Dim target = If(isZh, zhDict, enDict)
                        If Not target.ContainsKey(ns) Then target(ns) = New Dictionary(Of String, String)(StringComparer.Ordinal)
                        For Each kv In one
                            target(ns)(kv.Key) = kv.Value
                        Next
                    Next
                End Using
            Catch ex As Exception
                Logger.Warn("汉化：读取 " & IO.Path.GetFileName(jar) & " 失败：" & ex.Message)
            End Try
        Next

        Dim cache = LoadCache()
        Dim pending As New Dictionary(Of String, String)(StringComparer.Ordinal)
        rep.Keys = 0
        For Each kv In enDict
            rep.Keys += kv.Value.Count
            For Each item In kv.Value
                If zhDict.ContainsKey(kv.Key) AndAlso zhDict(kv.Key).ContainsKey(item.Key) Then Continue For
                Dim ck = kv.Key & "|" & item.Key
                If cache.Property(ck) IsNot Nothing Then Continue For
                If String.IsNullOrWhiteSpace(item.Value) Then Continue For
                If CjkRegex.IsMatch(item.Value) Then Continue For
                pending(ck) = item.Value
            Next
        Next
        rep.FromCache = cache.Count
        Progress?.Invoke("扫描完成：" & rep.Jars & " 个 Mod，" & rep.Keys & " 条文本，待翻译 " & pending.Count & " 条")

        If pending.Count > 0 Then
            TranslateAll(pending, cache, Engine, ApiBase, ApiKey, Model, Workers, rep, Progress)
            SaveCache(cache)
        End If

        Progress?.Invoke("正在打包汉化资源包……")
        rep.PackPath = BuildPack(Instance, enDict, zhDict, cache)
        sw.Stop()
        rep.Seconds = sw.Elapsed.TotalSeconds
        Return rep
    End Function

    Private Function ReadLang(e As ZipArchiveEntry) As Dictionary(Of String, String)
        Try
            Using s = e.Open()
                Using r As New StreamReader(s, Encoding.UTF8, True)
                    Dim txt = r.ReadToEnd()
                    If txt.Length = 0 Then Return Nothing
                    Dim o = JObject.Parse(txt)
                    Dim d As New Dictionary(Of String, String)(StringComparer.Ordinal)
                    For Each p In o.Properties()
                        Dim v = p.Value
                        If v.Type = JTokenType.String Then d(p.Name) = v.ToString()
                    Next
                    Return d
                End Using
            End Using
        Catch
            Return Nothing
        End Try
    End Function

    Private Function LoadCache() As JObject
        Try
            Dim f = CachePath()
            If File.Exists(f) Then Return JObject.Parse(File.ReadAllText(f, Encoding.UTF8))
        Catch ex As Exception
            Logger.Warn("汉化缓存读取失败：" & ex.Message)
        End Try
        Return New JObject()
    End Function

    Private Sub SaveCache(cache As JObject)
        Try
            File.WriteAllText(CachePath(), cache.ToString(Formatting.None), New UTF8Encoding(False))
        Catch ex As Exception
            Logger.Warn("汉化缓存保存失败：" & ex.Message)
        End Try
    End Sub

    Private Sub TranslateAll(pending As Dictionary(Of String, String), cache As JObject,
                             Engine As Integer, ApiBase As String, ApiKey As String, Model As String,
                             Workers As Integer, rep As L10nReport, Progress As Action(Of String))
        Dim chunks As New List(Of Dictionary(Of String, String))
        Dim cur As New Dictionary(Of String, String)(StringComparer.Ordinal)
        Dim curLen As Integer = 0
        For Each kv In pending
            cur(kv.Key) = kv.Value
            curLen += kv.Key.Length + kv.Value.Length + 8
            If curLen >= 1400 Then
                chunks.Add(cur)
                cur = New Dictionary(Of String, String)(StringComparer.Ordinal)
                curLen = 0
            End If
        Next
        If cur.Count > 0 Then chunks.Add(cur)

        Dim total = pending.Count
        Dim done As Integer = 0
        Dim failed As Integer = 0
        Dim lockObj As New Object()
        Dim workersNow = Math.Max(1, Math.Min(6, Workers))
        Progress?.Invoke("开始翻译：共 " & total & " 条，分 " & chunks.Count & " 批，并发 " & workersNow)

        Parallel.ForEach(chunks, New ParallelOptions With {.MaxDegreeOfParallelism = workersNow},
            Sub(chunk)
                Dim result As Dictionary(Of String, String) = Nothing
                For attempt = 1 To 3
                    Try
                        result = TranslateChunk(chunk, Engine, ApiBase, ApiKey, Model)
                        Exit For
                    Catch ex As Exception
                        If attempt = 3 Then
                            SyncLock lockObj
                                failed += chunk.Count
                                Logger.Warn("汉化批次失败：" & ex.Message)
                            End SyncLock
                        Else
                            Threading.Thread.Sleep(1200 * attempt)
                        End If
                    End Try
                Next
                If result IsNot Nothing Then
                    SyncLock lockObj
                        For Each kv In result
                            If chunk.ContainsKey(kv.Key) AndAlso Not String.IsNullOrWhiteSpace(kv.Value) Then
                                cache(kv.Key) = kv.Value
                                done += 1
                            End If
                        Next
                        rep.Newly = done
                        rep.Failed = failed
                        Progress?.Invoke("翻译中：" & (done + failed) & " / " & total & "（成功 " & done & "，失败 " & failed & "）")
                    End SyncLock
                End If
            End Sub)
        rep.Newly = done
        rep.Failed = failed
    End Sub

    Private Function TranslateChunk(chunk As Dictionary(Of String, String), Engine As Integer,
                                    ApiBase As String, ApiKey As String, Model As String) As Dictionary(Of String, String)
        Dim sys = "你是 Minecraft 模组本地化译者。把 JSON 里每个键对应的英文文本翻译成简体中文。" &
                  "要求：键名原样保留；占位符（%s、%d、%1$s、{0}）、颜色代码（§a 等）、换行符 \n 原样保留；" &
                  "术语用 Minecraft 官方简体中文译名；不要添加解释。只输出一个 JSON 对象，键与输入完全相同。"
        Dim userJson = JsonConvert.SerializeObject(chunk)
        Dim reply As String
        If Engine = 1 Then
            Dim baseUrl = If(String.IsNullOrWhiteSpace(ApiBase), "https://api.deepseek.com/v1", ApiBase.TrimEnd("/"c))
            Dim payload As New JObject From {
                {"model", If(String.IsNullOrWhiteSpace(Model), "deepseek-chat", Model)},
                {"temperature", 0.2},
                {"response_format", New JObject From {{"type", "json_object"}}},
                {"messages", New JArray(
                    New JObject From {{"role", "system"}, {"content", sys}},
                    New JObject From {{"role", "user"}, {"content", userJson}})}
            }
            Dim headers As New Dictionary(Of String, String) From {{"Authorization", "Bearer " & ApiKey}}
            reply = PostJson(baseUrl & "/chat/completions", headers, payload.ToString(Formatting.None))
            Dim o = JObject.Parse(reply)
            reply = o("choices")(0)("message")("content").ToString()
        Else
            Dim baseUrl = "http://127.0.0.1:11434"
            Dim payload As New JObject From {
                {"model", If(String.IsNullOrWhiteSpace(Model), "qwen2.5:7b", Model)},
                {"stream", False},
                {"format", "json"},
                {"options", New JObject From {{"temperature", 0.2}}},
                {"messages", New JArray(
                    New JObject From {{"role", "system"}, {"content", sys}},
                    New JObject From {{"role", "user"}, {"content", userJson}})}
            }
            reply = PostJson(baseUrl & "/api/chat", Nothing, payload.ToString(Formatting.None))
            Dim o = JObject.Parse(reply)
            reply = o("message")("content").ToString()
        End If
        Return ParseReply(reply, chunk)
    End Function

    Private Function ParseReply(reply As String, chunk As Dictionary(Of String, String)) As Dictionary(Of String, String)
        Dim txt = If(reply, "").Trim()
        If txt.StartsWith("```") Then
            Dim a = txt.IndexOf("{", StringComparison.Ordinal)
            Dim b = txt.LastIndexOf("}", StringComparison.Ordinal)
            If a >= 0 AndAlso b > a Then txt = txt.Substring(a, b - a + 1)
        End If
        Dim o = JObject.Parse(txt)
        Dim d As New Dictionary(Of String, String)(StringComparer.Ordinal)
        For Each p In o.Properties()
            If p.Value.Type = JTokenType.String Then d(p.Name) = p.Value.ToString()
        Next
        Return d
    End Function

    Private Function PostJson(url As String, headers As Dictionary(Of String, String), body As String) As String
        Using c As New HttpClient()
            c.Timeout = TimeSpan.FromSeconds(150)
            Dim req As New HttpRequestMessage(HttpMethod.Post, url)
            req.Content = New StringContent(body, Encoding.UTF8, "application/json")
            If headers IsNot Nothing Then
                For Each kv In headers
                    req.Headers.TryAddWithoutValidation(kv.Key, kv.Value) 
                Next
            End If
            Using resp = c.SendAsync(req).GetAwaiter().GetResult()
                Dim t = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                If Not resp.IsSuccessStatusCode Then
                    If CInt(resp.StatusCode) = 401 Then
                        Throw New Exception("API Key 无效或没填（401）。请到 版本设置 → 设置 → 一键汉化 里检查 Key，或把引擎改成 Ollama。")
                    End If
                    Throw New Exception("HTTP " & CInt(resp.StatusCode) & "：" & If(t.Length > 320, t.Substring(0, 320), t))
                End If
                Return t
            End Using
        End Using
    End Function

    Private Function BuildPack(Instance As McInstance, enDict As Dictionary(Of String, Dictionary(Of String, String)),
                               zhDict As Dictionary(Of String, Dictionary(Of String, String)), cache As JObject) As String
        Dim dir = Instance.PathIndie & "resourcepacks"
        Directory.CreateDirectory(dir)
        Dim packName = "PCL汉化_" & SafeName(Instance.Name)
        Dim outPath = dir & "\" & packName & ".zip"
        If File.Exists(outPath) Then File.Delete(outPath)
        Dim nsCount = 0
        Dim keyCount = 0
        Using fs = File.Create(outPath)
            Using za As New ZipArchive(fs, ZipArchiveMode.Create)
                AddText(za, "pack.mcmeta", New JObject From {
                    {"pack", New JObject From {
                        {"pack_format", PackFormatFor(Instance.Name)},
                        {"description", "PCL 一键汉化：" & Instance.Name & "（机器翻译，可能有错）"}}}
                }.ToString(Formatting.Indented))
                For Each kv In enDict
                    Dim ns = kv.Key
                    Dim merged As New JObject()
                    For Each item In kv.Value
                        Dim zh As String = Nothing
                        If zhDict.ContainsKey(ns) AndAlso zhDict(ns).ContainsKey(item.Key) Then
                            zh = zhDict(ns)(item.Key)
                        Else
                            Dim p = cache.Property(ns & "|" & item.Key)
                            If p IsNot Nothing Then zh = p.Value.ToString()
                        End If
                        If Not String.IsNullOrWhiteSpace(zh) Then
                            merged(item.Key) = zh
                            keyCount += 1
                        End If
                    Next
                    If merged.Count > 0 Then
                        AddText(za, "assets/" & ns & "/lang/zh_cn.json", merged.ToString(Formatting.Indented))
                        nsCount += 1
                    End If
                Next
                AddText(za, "PCL汉化说明.txt",
                        "这是 PCL 小白修改版生成的汉化资源包。" & vbCrLf &
                        "由机器翻译生成，专有名词和长句可能不准确；只影响文字，不改游戏内容。" & vbCrLf &
                        "不想要时，在游戏的 选项 → 资源包 里取消勾选，或删除这个 zip。" & vbCrLf &
                        "共 " & nsCount & " 个命名空间、" & keyCount & " 条文本。")
            End Using
        End Using
        TryEnablePack(Instance, packName)
        If nsCount = 0 Then Throw New Exception("没有找到可翻译的文本（可能这些 Mod 本身没有 en_us 语言文件，或已有中文）。")
        Return outPath
    End Function

    Private Function SafeName(s As String) As String
        Dim t = Regex.Replace(If(s, ""), "[\\/:*?""<>|]", "_").Trim()
        If t.Length > 40 Then t = t.Substring(0, 40)
        If t.Length = 0 Then t = "未命名"
        Return t
    End Function

    Private Sub AddText(za As ZipArchive, path As String, text As String)
        Dim e = za.CreateEntry(path, CompressionLevel.Optimal)
        Using s = e.Open()
            Using w As New StreamWriter(s, New UTF8Encoding(False))
                w.Write(text)
            End Using
        End Using
    End Sub

    Private Sub TryEnablePack(Instance As McInstance, packName As String)
        Dim optPath = Instance.PathIndie & "options.txt"
        Try
            If Not File.Exists(optPath) Then
                File.WriteAllText(optPath, "resourcePacks:[""file/" & packName & ".zip""]" & vbCrLf & "lang:zh_cn" & vbCrLf, New UTF8Encoding(False))
                Logger.Info("[L10N] 实例还没有 options.txt，已新建并启用资源包")
                Return
            End If
            Dim lines = File.ReadAllLines(optPath, Encoding.UTF8).ToList()
            Dim entry = "file/" & packName & ".zip"
            Dim idx = lines.FindIndex(Function(l) l.StartsWith("resourcePacks:", StringComparison.Ordinal))
            If idx >= 0 Then
                Dim raw = lines(idx).Substring("resourcePacks:".Length).Trim()
                Dim arr As JArray
                Try
                    arr = JArray.Parse(raw)
                Catch
                    arr = New JArray()
                End Try
                If Not arr.Any(Function(t) String.Equals(t.ToString(), entry, StringComparison.OrdinalIgnoreCase)) Then
                    arr.Add(entry)
                    If Not File.Exists(optPath & ".pclbak") Then File.Copy(optPath, optPath & ".pclbak", True)
                    lines(idx) = "resourcePacks:" & arr.ToString(Formatting.None)
                    File.WriteAllLines(optPath, lines, New UTF8Encoding(False))
                End If
            Else
                If Not File.Exists(optPath & ".pclbak") Then File.Copy(optPath, optPath & ".pclbak", True)
                lines.Add("resourcePacks:[""" & entry.Replace("\", "\\") & """]")
                File.WriteAllLines(optPath, lines, New UTF8Encoding(False))
            End If
            IniClearCache(optPath)
        Catch ex As Exception
            Logger.Warn("汉化资源包自动启用失败（不影响生成）：" & ex.Message)
        End Try
    End Sub


    ' 自动化验证用：设置 PCL_L10N_TEST=实例名 后启动，后台跑一次汉化并写日志
    Public Sub TestHook()
        Dim name As String = Environment.GetEnvironmentVariable("PCL_L10N_TEST")
        If String.IsNullOrEmpty(name) Then Return
        Dim key As String = Environment.GetEnvironmentVariable("PCL_L10N_KEY")
        RunInNewThread(
        Sub()
            Try
                Logger.Info("[L10N] 测试开始，实例=" & name)
                Dim inst As New McInstance(name)
                Dim rep = RunL10n(inst, 1, "https://api.deepseek.com/v1", key, "deepseek-chat", 2,
                                  Sub(m) Logger.Info("[L10N] " & m))
                Logger.Info("[L10N] 完成：键 " & rep.Keys & "，新译 " & rep.Newly & "，失败 " & rep.Failed &
                            "，用时 " & Math.Round(rep.Seconds) & "s，包=" & rep.PackPath)
            Catch ex As Exception
                Logger.Error(ex, "[L10N] 测试失败")
            End Try
        End Sub, "L10NTest")
    End Sub



    Public Function OllamaReady() As Boolean
        Try
            Using wc As New WebClient()
                wc.Headers.Add("Accept", "application/json")
                Dim s = wc.DownloadString("http://127.0.0.1:11434/api/tags")
                Return Not String.IsNullOrEmpty(s)
            End Using
        Catch
            Return False
        End Try
    End Function

    Public Sub RunQuick()
        Dim inst = McInstanceSelected
        If inst Is Nothing Then
            Hint("先在下面选一个版本，再点汉化")
            Return
        End If
        Dim engine = Settings.Get(Of Integer)("EasyL10nEngine")
        Dim key = Settings.Get(Of String)("EasyL10nApiKey")
        If String.IsNullOrWhiteSpace(key) Then key = Environment.GetEnvironmentVariable("PCL_L10N_KEY")
        Dim model = If(engine = 1, Settings.Get(Of String)("EasyL10nApiModel"), Settings.Get(Of String)("EasyL10nModel"))
        If engine = 0 AndAlso Not OllamaReady() Then
            MyMsgBox("没连上本机的 Ollama（127.0.0.1:11434），所以没法用本地模型翻译。" & vbCrLf & vbCrLf &
                     "两个办法：" & vbCrLf & "1. 先装 Ollama 并拉一个模型（ollama pull qwen2.5:7b），再点一次；" & vbCrLf &
                     "2. 改成 DeepSeek：启动 → 版本设置 → 设置 → 一键汉化，把引擎换成 DeepSeek 并填 API Key。", "Ollama 没启动")
            Return
        End If
        If engine = 1 AndAlso String.IsNullOrWhiteSpace(key) Then
            MyMsgBox("DeepSeek API 需要先填 API Key：" & vbCrLf & "启动 → 版本设置 → 设置 → 「一键汉化」卡片里填。" & vbCrLf & vbCrLf &
                     "或者把引擎改成「本地模型（Ollama）」，免费但要先装 Ollama。", "还没配置 API Key")
            Return
        End If
        Hint("正在汉化「" & inst.Name & "」……")
        Dim instName = inst.Name
        RunInNewThread(
        Sub()
            Try
                Dim rep = RunL10n(inst, engine, Settings.Get(Of String)("EasyL10nApiBase"), key, model,
                                  Settings.Get(Of Integer)("EasyL10nWorkers"),
                                  Sub(m) RunInUi(Sub() Hint(m)))
                RunInUi(Sub()
                            Hint("汉化完成：" & rep.Keys & " 条，翻译 " & rep.Newly & " 条，失败 " & rep.Failed & " 条")
                            MyMsgBox("「" & instName & "」的汉化包已生成并启用：" & vbCrLf & rep.PackPath & vbCrLf & vbCrLf &
                                     "共 " & rep.Jars & " 个 Mod、" & rep.Keys & " 条文本，本次翻译 " & rep.Newly & " 条" &
                                     If(rep.Failed > 0, "，失败 " & rep.Failed & " 条（再点一次重试）", "") & "。" & vbCrLf &
                                     "进游戏就是中文；不想要就在 选项 → 资源包 里取消勾选。", "汉化完成")
                        End Sub)
            Catch ex As Exception
                RunInUi(Sub()
                            Hint("汉化失败：" & ex.Message)
                            MyMsgBox("汉化失败：" & ex.Message & vbCrLf & vbCrLf &
                                     If(engine = 0, "如果是连接失败，请确认 Ollama 正在运行，并且已经拉过模型。", "请检查 API Key、网络和余额。"),
                                     "汉化失败", IsWarn:=True)
                        End Sub)
            End Try
        End Sub, "EasyL10n")
    End Sub

End Module
