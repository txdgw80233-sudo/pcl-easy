Imports System.Diagnostics
Imports System.IO
Imports System.Net
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks
Imports Newtonsoft.Json.Linq

''' <summary>
''' 樱花穿透（SakuraFrp）联机支持：用访问密钥调 OpenAPI 管理隧道，并拉起 frpc 建立公网映射。
''' </summary>
Public Module EasyLink

    Private Const ApiBase As String = "https://api.natfrp.com/v4/"
    Private Const ClientsUrl As String = "https://api.natfrp.com/v4/system/clients"

    Public Class TunnelInfo
        Public Id As String = ""
        Public Name As String = ""
        Public Kind As String = ""
        Public LocalPort As Integer
        Public Remote As String = ""
        Public Node As String = ""
        Public Overrides Function ToString() As String
            Return If(Name = "", "隧道 " & Id, Name)
        End Function
    End Class

    Public LastError As String = ""
    Public LastAddress As String = ""
    Public FrpcRunning As Boolean = False

    Private FrpcProcess As Process
    Private FrpcLog As New StringBuilder
    Private ReadOnly LogLock As New Object

    #Region "设置"

    Public Function GetToken() As String
        Return If(Settings.Get(Of String)("EasyLinkToken"), "")
    End Function

    Public Sub SetToken(Token As String)
        Settings.Set("EasyLinkToken", If(Token, "").Trim())
    End Sub

    Public Function GetTunnelId() As String
        Return If(Settings.Get(Of String)("EasyLinkTunnel"), "")
    End Function

    Public Sub SetTunnelId(Id As String)
        Settings.Set("EasyLinkTunnel", If(Id, "").Trim())
    End Sub

    Public Function GetLocalPort() As Integer
        Dim P As Integer = Settings.Get(Of Integer)("EasyLinkPort")
        If P < 1 OrElse P > 65535 Then P = 25565
        Return P
    End Function

    Public Sub SetLocalPort(P As Integer)
        If P < 1 OrElse P > 65535 Then Return
        Settings.Set("EasyLinkPort", P)
    End Sub

    Public Function AutoStopOnGameExit() As Boolean
        Return Settings.Get(Of Boolean)("EasyLinkAutoStop")
    End Function

    #End Region

    #Region "API"

    Private Function ApiRequest(Method As String, Path As String, Body As String) As JToken
        Dim Token = GetToken()
        If Token = "" Then Throw New Exception("还没有填访问密钥。到樱花穿透官网的「用户信息」页复制访问密钥，再粘到这里。")
        Dim Req = CType(WebRequest.Create(ApiBase & Path), HttpWebRequest)
        Req.Method = Method
        Req.Timeout = 15000
        Req.ReadWriteTimeout = 15000
        Req.UserAgent = "PCL-Easy/1.0"
        Req.Headers.Add("Authorization", "Bearer " & Token)
        If Body IsNot Nothing Then
            Req.ContentType = "application/x-www-form-urlencoded"
            Dim Data = Encoding.UTF8.GetBytes(Body)
            Req.ContentLength = Data.Length
            Using S = Req.GetRequestStream()
                S.Write(Data, 0, Data.Length)
            End Using
        End If
        Try
            Using Resp = CType(Req.GetResponse(), HttpWebResponse)
                Using Reader As New StreamReader(Resp.GetResponseStream(), Encoding.UTF8)
                    Return JToken.Parse(Reader.ReadToEnd())
                End Using
            End Using
        Catch ex As WebException
            Dim Detail As String = ""
            Try
                If ex.Response IsNot Nothing Then
                    Using Reader As New StreamReader(ex.Response.GetResponseStream(), Encoding.UTF8)
                        Detail = Reader.ReadToEnd()
                    End Using
                End If
            Catch
            End Try
            If Detail <> "" Then
                Try
                    Dim J = JToken.Parse(Detail)
                    If J("msg") IsNot Nothing Then Detail = J("msg").ToString()
                Catch
                End Try
            End If
            Throw New Exception(If(Detail = "", "网络请求失败，请检查网络后重试。", Detail))
        End Try
    End Function

    ''' <summary>拉取当前账户的隧道列表。</summary>
    Public Function ListTunnels() As List(Of TunnelInfo)
        Dim Result As New List(Of TunnelInfo)
        Dim J = ApiRequest("GET", "tunnels", Nothing)
        Dim Arr As JArray = Nothing
        If TypeOf J Is JArray Then
            Arr = CType(J, JArray)
        ElseIf J("tunnels") IsNot Nothing Then
            Arr = TryCast(J("tunnels"), JArray)
        End If
        If Arr Is Nothing Then Return Result
        For Each Item In Arr
            Dim T As New TunnelInfo With {
                .Id = If(Item("id") Is Nothing, "", Item("id").ToString()),
                .Name = If(Item("name") Is Nothing, "", Item("name").ToString()),
                .Kind = If(Item("type") Is Nothing, "", Item("type").ToString()),
                .Node = If(Item("node") Is Nothing, "", Item("node").ToString())
            }
            If Item("local_port") IsNot Nothing Then Integer.TryParse(Item("local_port").ToString(), T.LocalPort)
            T.Remote = ParseRemote(Item("remote"))
            Result.Add(T)
        Next
        Return Result
    End Function

    Private Function ParseRemote(Remote As JToken) As String
        If Remote Is Nothing Then Return ""
        If Remote.Type = JTokenType.String Then Return Remote.ToString()
        If Remote.Type = JTokenType.Object Then
            Dim Host = If(Remote("host") IsNot Nothing, Remote("host").ToString(), If(Remote("domain") IsNot Nothing, Remote("domain").ToString(), ""))
            Dim Port = If(Remote("port") IsNot Nothing, Remote("port").ToString(), "")
            If Host <> "" AndAlso Port <> "" Then Return Host & ":" & Port
            If Host <> "" Then Return Host
        End If
        Return ""
    End Function

    ''' <summary>尝试自动建一条 TCP 隧道（免费节点）。失败时返回 Nothing 并写入 LastError。</summary>
    Public Function EnsureTunnel(Name As String, LocalPort As Integer) As TunnelInfo
        Dim List_ = ListTunnels()
        For Each T In List_
            If T.Name = Name AndAlso T.Kind.ToLower() = "tcp" Then Return T
        Next
        Return CreateTunnel(Name, LocalPort)
    End Function

    Public Function CreateTunnel(Name As String, LocalPort As Integer) As TunnelInfo
        LastError = ""
        Try
            Dim Nodes = PickFreeNodes()
            If Nodes.Count = 0 Then
                LastError = "没有找到可用的免费节点，请到官网手动新建一条 TCP 隧道后再回来选。"
                Return Nothing
            End If
            For Each Node In Nodes.Take(10)
                Try
                    Dim Body = "name=" & Uri.EscapeDataString(If(Name = "", "PCL联机", Name)) &
                               "&type=tcp&node=" & Uri.EscapeDataString(Node) &
                               "&local_ip=127.0.0.1&local_port=" & LocalPort
                    Dim J = ApiRequest("POST", "tunnels", Body)
                    Dim T As New TunnelInfo With {.Name = Name, .Kind = "tcp", .LocalPort = LocalPort, .Node = Node}
                    If J("id") IsNot Nothing Then T.Id = J("id").ToString()
                    T.Remote = ParseRemote(J("remote"))
                    If T.Id <> "" Then Return T
                    LastError = "服务器没有返回隧道 ID（节点 " & Node & "），请到官网确认是否创建成功。"
                Catch ex As Exception
                    LastError = ex.Message
                End Try
            Next
            Return Nothing
        Catch ex As Exception
            LastError = ex.Message
            Return Nothing
        End Try
    End Function

    Private Function PickFreeNodes() As List(Of String)
        Dim Ids As New List(Of String)
        Try
            Dim J = ApiRequest("GET", "nodes", Nothing)
            If TypeOf J Is JArray Then
                For Each N In CType(J, JArray)
                    Dim Id = If(N("id") Is Nothing, "", N("id").ToString())
                    Dim Vip As Boolean = False
                    If N("vip") IsNot Nothing Then Boolean.TryParse(N("vip").ToString(), Vip)
                    If Id <> "" AndAlso Not Vip Then Ids.Add(Id)
                Next
            ElseIf TypeOf J Is JObject Then
                For Each P In CType(J, JObject).Properties()
                    Dim Vip As Boolean = False
                    If P.Value("vip") IsNot Nothing Then Boolean.TryParse(P.Value("vip").ToString(), Vip)
                    If Not Vip Then Ids.Add(P.Name)
                Next
            End If
        Catch
        End Try
        Return Ids
    End Function

    #End Region

    #Region "frpc"

    Private Function FrpcFile() As String
        Return Paths.Base & "PCL\link\frpc.exe"
    End Function

    ''' <summary>确保 frpc.exe 存在，没有就从官方下载。</summary>
    Public Function EnsureFrpc() As Boolean
        LastError = ""
        Dim FilePath = FrpcFile()
        If IO.File.Exists(FilePath) AndAlso New FileInfo(FilePath).Length > 1024 * 1024 Then Return True
        Try
            Hint("正在下载联机组件 frpc……")
            Dim Url = GetFrpcUrl()
            If Url = "" Then
                LastError = "获取下载地址失败，请检查网络。"
                Return False
            End If
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath))
            Dim Temp = FilePath & ".tmp"
            Using Client As New WebClient()
                Client.Headers.Add("User-Agent", "PCL-Easy/1.0")
                Client.DownloadFile(Url, Temp)
            End Using
            If Not IO.File.Exists(Temp) OrElse New FileInfo(Temp).Length < 1024 * 1024 Then
                LastError = "下载的联机组件不完整，请重试。"
                Return False
            End If
            File.Delete(FilePath)
            File.Move(Temp, FilePath)
            Return True
        Catch ex As Exception
            LastError = "下载联机组件失败：" & ex.Message
            Return False
        End Try
    End Function

    Private Function GetFrpcUrl() As String
        Try
            Using Client As New WebClient()
                Client.Headers.Add("User-Agent", "PCL-Easy/1.0")
                Dim Json = Client.DownloadString(ClientsUrl)
                Dim J = JToken.Parse(Json)
                Dim Amd64 = J("frpc")?("archs")?("windows_amd64")?("url")
                If Amd64 IsNot Nothing Then Return Amd64.ToString()
                If Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") = "ARM64" Then
                    Dim Arm64 = J("frpc")?("archs")?("windows_arm64")?("url")
                    If Arm64 IsNot Nothing Then Return Arm64.ToString()
                End If
            End Using
        Catch
        End Try
        Return ""
    End Function

    ''' <summary>启动 frpc，映射本地端口到公网。</summary>
    Public Function StartLink(TunnelId As String, LocalPort As Integer) As Boolean
        LastError = ""
        StopLink()
        If GetToken() = "" Then
            LastError = "还没有填访问密钥。"
            Return False
        End If
        If TunnelId = "" Then
            LastError = "还没有选隧道。"
            Return False
        End If
        If Not EnsureFrpc() Then Return False
        Try
            Dim PSI As New ProcessStartInfo With {
                .FileName = FrpcFile(),
                .Arguments = "--disable_log_color -f " & GetToken() & ":" & TunnelId,
                .UseShellExecute = False,
                .CreateNoWindow = True,
                .StandardOutputEncoding = System.Text.Encoding.GetEncoding(936),
                .StandardErrorEncoding = System.Text.Encoding.GetEncoding(936),
                .RedirectStandardOutput = True,
                .RedirectStandardError = True,
                .WorkingDirectory = Path.GetDirectoryName(FrpcFile())
            }
            SyncLock LogLock
                FrpcLog.Clear()
            End SyncLock
            FrpcProcess = New Process With {.StartInfo = PSI, .EnableRaisingEvents = True}
            AddHandler FrpcProcess.OutputDataReceived, AddressOf OnFrpcOutput
            AddHandler FrpcProcess.ErrorDataReceived, AddressOf OnFrpcOutput
            FrpcProcess.Start()
            FrpcProcess.BeginOutputReadLine()
            FrpcProcess.BeginErrorReadLine()
            FrpcRunning = True
            SetLocalPort(LocalPort)
            Logger.Info("联机：已启动 frpc，隧道 " & TunnelId & "，本地端口 " & LocalPort)
            Return True
        Catch ex As Exception
            LastError = "启动联机组件失败：" & ex.Message
            Return False
        End Try
    End Function

    Private Sub OnFrpcOutput(sender As Object, e As DataReceivedEventArgs)
        If e.Data Is Nothing Then Return
        SyncLock LogLock
            FrpcLog.AppendLine(e.Data)
            If FrpcLog.Length > 20000 Then FrpcLog.Remove(0, 8000)
        End SyncLock
        Try
            Dim M = Regex.Match(e.Data, "(?:远程地址|remote address)[：:\s]*([A-Za-z0-9\.\-]+:\d{2,5})", RegexOptions.IgnoreCase)
            If M.Success Then LastAddress = M.Groups(1).Value
            Dim M2 = Regex.Match(e.Data, "([A-Za-z0-9\-]+\.natfrp\.(?:com|cloud|top):\d{2,5})", RegexOptions.IgnoreCase)
            If M2.Success Then LastAddress = M2.Groups(1).Value
            Dim M3 = Regex.Match(e.Data, ">>\s*([A-Za-z0-9\.\-]+:\d{2,5})\s*<<")
            If M3.Success AndAlso Regex.IsMatch(M3.Groups(1).Value, "[a-zA-Z]") Then LastAddress = M3.Groups(1).Value
            Dim M4 = Regex.Match(e.Data, "\b([a-z0-9\-]+(?:\.[a-z0-9\-]+)+:\d{2,5})\b")
            If LastAddress = "" AndAlso M4.Success AndAlso Regex.IsMatch(M4.Groups(1).Value, "[a-z]") Then LastAddress = M4.Groups(1).Value
        Catch
        End Try
    End Sub

    Public Function GetFrpcLog() As String
        SyncLock LogLock
            Return FrpcLog.ToString()
        End SyncLock
    End Function

    Public Sub StopLink()
        Try
            If FrpcProcess IsNot Nothing AndAlso Not FrpcProcess.HasExited Then
                FrpcProcess.Kill()
                FrpcProcess.WaitForExit(3000)
            End If
        Catch
        Finally
            FrpcProcess = Nothing
            FrpcRunning = False
        End Try
    End Sub

    #End Region

    #Region "本地端口"

    ''' <summary>从最近一次游戏日志里读局域网端口。</summary>
    Public Function GuessLanPort() As Integer
        Try
            Dim Folder = McFolderSelected
            If Folder = "" Then Return 0
            Dim Ver = Folder & "versions\"
            If Not Directory.Exists(Ver) Then Return 0
            Dim Newest As FileInfo = Nothing
            For Each D In Directory.GetDirectories(Ver)
                Dim LogFile = Path.Combine(D, "logs\latest.log")
                If IO.File.Exists(LogFile) Then
                    Dim F As New FileInfo(LogFile)
                    If Newest Is Nothing OrElse F.LastWriteTimeUtc > Newest.LastWriteTimeUtc Then Newest = F
                End If
            Next
            If Newest Is Nothing Then Return 0
            Dim Lines = IO.File.ReadAllLines(Newest.FullName).Reverse().Take(600).ToArray()
            For Each Line In Lines
                Dim M = Regex.Match(Line, "(?:Local game hosted on port|本地游戏.*?端口|Started serving on)\D*(\d{2,5})", RegexOptions.IgnoreCase)
                If M.Success Then
                    Dim P As Integer
                    If Integer.TryParse(M.Groups(1).Value, P) AndAlso P > 0 AndAlso P < 65536 Then Return P
                End If
            Next
        Catch
        End Try
        Return 0
    End Function

    #End Region

End Module
