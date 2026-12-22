using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;

public class MockTwitchUser
{
    public string UserId;
    public string UserLogin;
    public string UserName;
}

public class MockTwitchUserEx
{
    public string UserId { get; set; }
    public string UserLogin { get; set; }
    public string UserName { get; set; }
    public string Game { get; set; }
    public string ChannelTitle { get; set; }
}

public class MockGlobalVariableValue
{
    public string VariableName { get; set; }
    public object Value { get; set; }
    public DateTime LastWrite { get; set; }
}

public class MockCPH
{
    public Dictionary<string, object> Args = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, object> Globals = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, object> TempGlobals = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Dictionary<string, object>> UserVars = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
    public List<string> SentMessages = new List<string>();
    public List<string> Logs = new List<string>();
    public MockTwitchUser ConnectedBroadcaster = null;
    public Dictionary<string, MockTwitchUserEx> ExtendedUsers = new Dictionary<string, MockTwitchUserEx>(StringComparer.OrdinalIgnoreCase);

    public MockTwitchUser TwitchGetBroadcaster()
    {
        return ConnectedBroadcaster;
    }

    public MockTwitchUserEx TwitchGetExtendedUserInfoById(string userId)
    {
        if (string.IsNullOrEmpty(userId)) return null;
        return ExtendedUsers.TryGetValue(userId, out var info) ? info : null;
    }

    public void SetMockUserVar(string userKey, string varName, object value)
    {
        if (!UserVars.TryGetValue(userKey, out var d))
        {
            d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            UserVars[userKey] = d;
        }
        d[varName] = value;
    }

    public T GetTwitchUserVarById<T>(string userId, string varName, bool persisted = true)
    {
        if (!string.IsNullOrEmpty(userId) && UserVars.TryGetValue(userId, out var d) && d.TryGetValue(varName, out var raw) && raw != null)
        {
            if (raw is T typed) return typed;
            try { return (T)Convert.ChangeType(raw, typeof(T)); } catch { }
        }
        return default(T);
    }

    public T GetTwitchUserVar<T>(string userName, string varName, bool persisted = true)
    {
        if (!string.IsNullOrEmpty(userName) && UserVars.TryGetValue(userName, out var d) && d.TryGetValue(varName, out var raw) && raw != null)
        {
            if (raw is T typed) return typed;
            try { return (T)Convert.ChangeType(raw, typeof(T)); } catch { }
        }
        return default(T);
    }

    public List<MockGlobalVariableValue> GetTwitchUserVarValues(bool persisted = true)
    {
        var list = new List<MockGlobalVariableValue>();
        if (!persisted) return list;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ud in UserVars.Values)
        {
            foreach (var kv in ud)
            {
                if (seen.Add(kv.Key))
                    list.Add(new MockGlobalVariableValue { VariableName = kv.Key, Value = kv.Value, LastWrite = DateTime.UtcNow });
            }
        }
        return list;
    }

    public bool TryGetArg<T>(string argName, out T value)
    {
        if (Args.TryGetValue(argName, out object raw) && raw != null)
        {
            if (raw is T typed)
            {
                value = typed;
                return true;
            }
            try
            {
                value = (T)Convert.ChangeType(raw, typeof(T));
                return true;
            }
            catch { }
        }
        value = default(T);
        return false;
    }

    public void SetArgument(string name, object value)
    {
        Args[name] = value;
    }

    public T GetGlobalVar<T>(string varName, bool persisted = true)
    {
        object raw = null;
        if (!persisted && TempGlobals.TryGetValue(varName, out raw) && raw != null)
        {
            if (raw is T typed) return typed;
            try { return (T)Convert.ChangeType(raw, typeof(T)); } catch { }
        }
        if (Globals.TryGetValue(varName, out raw) && raw != null)
        {
            if (raw is T typed) return typed;
            try { return (T)Convert.ChangeType(raw, typeof(T)); } catch { }
        }
        return default(T);
    }

    public List<MockGlobalVariableValue> GetGlobalVarValues(bool persisted = true)
    {
        var dict = persisted ? Globals : TempGlobals;
        var list = new List<MockGlobalVariableValue>();
        foreach (var kv in dict)
        {
            list.Add(new MockGlobalVariableValue
            {
                VariableName = kv.Key,
                Value = kv.Value,
                LastWrite = DateTime.UtcNow
            });
        }
        return list;
    }

    public void UnsetGlobalVar(string varName, bool persisted = true) { if (varName != null) (persisted ? Globals : TempGlobals).Remove(varName); }


    public void SetGlobalVar(string varName, object value, bool persisted = true)
    {
        (persisted ? Globals : TempGlobals)[varName] = value;
    }

    public void SendMessage(string message, bool bot = true)
    {
        SentMessages.Add(message);
    }

    public void LogInfo(string msg) { Logs.Add("INFO: " + msg); }
    public void LogWarn(string msg) { Logs.Add("WARN: " + msg); }
    public void LogError(string msg) { Logs.Add("ERROR: " + msg); }
}

public class MockCPHBase
{
    public MockCPH CPH = new MockCPH();
    public Dictionary<string, object> args { get { return CPH.Args; } }
}

public class TestableAIChat : CPHInline
{
    public DateTime FakeUtcNow = new DateTime(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
    public string FakeBaseDir = "";
    public string FakePluginRootDir = "";
    public string MockOsCulture = "de-DE";
    public Dictionary<string, string> FakeEnvVars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public Func<string, int, string> OnFetchReleaseJson;
    public Func<string, int, string> OnDownloadImportString;
    public Func<string, string, Dictionary<string, string>, int, object> OnSendAiHttpPost;
    public Func<string, string, bool> OnCreateReadmeShortcut;
    public bool ClipboardResult = true;
    public string LastClipboardText = null;
    public List<string> DownloadedUrls = new List<string>();

    protected override DateTime GetUtcNow() { return FakeUtcNow; }
    protected override string GetOsCultureName() { return MockOsCulture; }

    protected override string GetEnvironmentVariableValue(string name)
    {
        string val;
        return FakeEnvVars.TryGetValue(name, out val) ? val : null;
    }

    protected override string GetBaseDirectory()
    {
        return string.IsNullOrEmpty(FakeBaseDir) ? base.GetBaseDirectory() : FakeBaseDir;
    }

    protected override string GetPluginRootDirectory()
    {
        return string.IsNullOrEmpty(FakePluginRootDir) ? base.GetPluginRootDirectory() : FakePluginRootDir;
    }

    public string TestResolveSystemPromptVariables(string template, string userName)
    {
        return ResolveSystemPromptVariables(template, userName);
    }

    public List<string> TestCollectPromptVarTokens()
    {
        var entries = CollectAvailablePromptVariables();
        var tokens = new List<string>();
        for (int i = 0; i < entries.Count; i++) tokens.Add(entries[i].InsertToken);
        return tokens;
    }

    protected override bool TryCreatePluginReadmeShortcut(string pluginRoot, string repoUrl)
    {
        return OnCreateReadmeShortcut != null ? OnCreateReadmeShortcut(pluginRoot, repoUrl) : false;
    }

    public string CallGetDataDirectory() { return GetDataDirectory(); }
    public string CallGetApiKeyFilePath() { return GetApiKeyFilePath(); }
    public string CallGetGitHubTokenFilePath() { return GetGitHubTokenFilePath(); }
    public AiPluginSettings TestLoadSettings(bool forceReload = false) { return LoadSettingsFromDiskCached(forceReload); }
    public bool TestSaveSettings(AiPluginSettings s, bool createBackup = true) { return SaveSettingsWithBackup(s, createBackup); }
    public bool TestHasLegacySettings() { return HasLegacySettings(); }
    public string TestGetSettingsFilePath() { return GetSettingsFilePath(); }
    public string TestGetSettingsBackupsDirectory() { return GetSettingsBackupsDirectory(); }
    public string TestGetUpdateVersionDirectory(string folder) { return GetUpdateVersionDirectory(folder); }
    public string TestBuildSettingsXaml() { return BuildSettingsXaml(); }

    protected override string FetchLatestReleaseJson(string apiUrl, int timeoutMs)
    {
        return OnFetchReleaseJson != null ? OnFetchReleaseJson(apiUrl, timeoutMs) : null;
    }

    private string _lastMockPayload;

    protected override string DownloadImportString(string rawUrl, int timeoutMs)
    {
        if (rawUrl != null && rawUrl.EndsWith("/SHA256SUMS", StringComparison.OrdinalIgnoreCase))
        {
            if (OnDownloadImportString != null)
            {
                string custom = OnDownloadImportString(rawUrl, timeoutMs);
                if (!string.IsNullOrEmpty(custom)) return custom;
            }
            if (!string.IsNullOrEmpty(_lastMockPayload))
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    string h = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(_lastMockPayload))).Replace("-", "").ToLowerInvariant();
                    return h + "  import.sb\n" + h + "  update.sb\n";
                }
            }
            return null;
        }
        DownloadedUrls.Add(rawUrl);
        string res = OnDownloadImportString != null ? OnDownloadImportString(rawUrl, timeoutMs) : null;
        if (!string.IsNullOrEmpty(res)) _lastMockPayload = res;
        return res;
    }

    protected override bool TryCopyToClipboard(string text)
    {
        LastClipboardText = text;
        return ClipboardResult;
    }

    // Override protected HttpPostResult using reflection-friendly helper via derived method
    public Func<string, string, Dictionary<string, string>, int, Tuple<int, string, string>> OnAiPost;

    public void ResetStaticCooldowns()
    {
        FieldInfo field = typeof(CPHInline).GetField("UserCooldownMap", BindingFlags.Static | BindingFlags.NonPublic);
        if (field != null)
        {
            var dict = field.GetValue(null) as Dictionary<string, DateTime>;
            if (dict != null) dict.Clear();
        }
    }

    // Because HttpPostResult is private in CPHInline, we test real HTTP flow via a local TcpListener/HttpListener OR test internal hooks.
}

public class Program
{
    private static int _passed = 0;
    private static int _failed = 0;

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception("Assertion failed: " + message);
    }

    private static void RunTest(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine("  [PASS] " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("  [FAIL] " + name + " -> " + ex.Message);
        }
    }

    // Local loopback HTTP mock server for end-to-end real HttpWebRequest testing!
    private class MockHttpServer : IDisposable
    {
        private readonly System.Net.HttpListener _listener;
        private readonly System.Threading.Thread _thread;
        private volatile bool _running = true;
        public readonly string BaseUrl;
        public List<RecordedRequest> Requests = new List<RecordedRequest>();
        public Func<RecordedRequest, Tuple<int, string>> Handler;

        public class RecordedRequest
        {
            public string Path;
            public string Body;
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public MockHttpServer()
        {
            int port = GetFreePort();
            BaseUrl = "http://127.0.0.1:" + port + "/";
            _listener = new System.Net.HttpListener();
            _listener.Prefixes.Add(BaseUrl);
            _listener.Start();
            _thread = new System.Threading.Thread(Loop) { IsBackground = true };
            _thread.Start();
        }

        private static int GetFreePort()
        {
            var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            l.Start();
            int port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private void Loop()
        {
            while (_running)
            {
                try
                {
                    var ctx = _listener.GetContext();
                    var rec = new RecordedRequest { Path = ctx.Request.RawUrl };
                    foreach (string key in ctx.Request.Headers.AllKeys)
                        rec.Headers[key] = ctx.Request.Headers[key];
                    using (var sr = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                        rec.Body = sr.ReadToEnd();

                    Requests.Add(rec);

                    Tuple<int, string> resp = Handler != null
                        ? Handler(rec)
                        : Tuple.Create(200, "{}");

                    ctx.Response.StatusCode = resp.Item1;
                    ctx.Response.ContentType = "application/json";
                    byte[] bytes = Encoding.UTF8.GetBytes(resp.Item2 ?? "");
                    ctx.Response.ContentLength64 = bytes.Length;
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    ctx.Response.OutputStream.Close();
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        public void Dispose()
        {
            _running = false;
            try { _listener.Stop(); } catch { }
            try { _listener.Close(); } catch { }
        }
    }

    private static TestableAIChat CreateBot(string tempDir)
    {
        var bot = new TestableAIChat();
        bot.ResetStaticCooldowns();
        bot.FakeBaseDir = tempDir;
        bot.FakePluginRootDir = Path.Combine(Path.Combine(tempDir, "plugins"), "sbot_ai_chat");
        bot.CPH.Args["aiChatCheckForUpdates"] = "false"; // Avoid external network in unit tests
        return bot;
    }

    public static int Main()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", ".."));
        string importSbPath = Path.Combine(repoRoot, "import.sb");
        string updateSbPath = Path.Combine(repoRoot, "update.sb");
        string validImportSb = File.Exists(importSbPath) ? File.ReadAllText(importSbPath, Encoding.ASCII).Trim() : "";
        string validUpdateSb = File.Exists(updateSbPath) ? File.ReadAllText(updateSbPath, Encoding.ASCII).Trim() : "";

        string tempRoot = Path.Combine(Path.GetTempPath(), "sbot_ai_chat_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        Console.WriteLine("Running Streamer.bot AI Chat (C# 7.3) Unit & Integration Tests...");

        try
        {
            using (var server = new MockHttpServer())
            {
                RunTest("1. Gemini 3.5 native call omits deprecated thinkingBudget + x-goog-api-key + token stats", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"internal thought\",\"thought\":true},{\"text\":\"**Hallo!** Das ist `Gemini`.\"}]}}],\"usageMetadata\":{\"promptTokenCount\":25,\"candidatesTokenCount\":12,\"thoughtsTokenCount\":3}}");

                    string dir = Path.Combine(tempRoot, "t1");
                    string dataDir = Path.Combine(Path.Combine(Path.Combine(dir, "plugins"), "sbot_ai_chat"), "data");
                    Directory.CreateDirectory(dataDir);
                    File.WriteAllText(Path.Combine(dataDir, "api_key.txt"), "# comment\nTEST_GEMINI_KEY_123\n");

                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatProvider"] = "gemini";
                    bot.CPH.Args["aiChatModel"] = "gemini-3.5-flash-lite";
                    bot.CPH.Args["aiChatGeminiThinkingBudget"] = "0"; // Even legacy config=0 must be omitted on Gemini 3.5+!
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1beta/models/{model}:generateContent";
                    bot.CPH.Args["aiChatLanguage"] = "de";
                    bot.CPH.Args["user"] = "Alice";
                    bot.CPH.Args["userId"] = "u1";
                    bot.CPH.Args["rawInput"] = "Sag Hallo";

                    Assert(bot.Execute(), "Execute returned false");
                    Assert(server.Requests.Count == 1, "Expected 1 HTTP request");
                    Assert(server.Requests[0].Path.Contains("gemini-3.5-flash-lite:generateContent"), "Model placeholder not substituted");
                    Assert(server.Requests[0].Headers["x-goog-api-key"] == "TEST_GEMINI_KEY_123", "x-goog-api-key header missing");

                    JObject reqJson = JObject.Parse(server.Requests[0].Body);
                    Assert(reqJson["generationConfig"]["thinkingConfig"] == null, "Gemini 3.5+ must omit deprecated thinkingBudget");
                    Assert(bot.CPH.SentMessages.Count == 1, "Expected 1 chat message");
                    Assert(bot.CPH.SentMessages[0] == "@Alice Hallo! Das ist Gemini.", "Unexpected chat reply: " + bot.CPH.SentMessages[0]);
                    Assert(bot.CPH.Args["aiResponse"].ToString() == "Hallo! Das ist Gemini.", "aiResponse arg mismatch");
                    Assert((int)bot.CPH.Args["aiInputTokens"] == 25, "aiInputTokens mismatch");
                    Assert((int)bot.CPH.Args["aiOutputTokens"] == 15, "aiOutputTokens (12+3 thoughts) mismatch");
                });

                RunTest("2. Legacy Gemini 2.5 sends thinkingBudget=0 and auto-retries on generic HTTP 400", () =>
                {
                    server.Requests.Clear();
                    int callCount = 0;
                    server.Handler = req =>
                    {
                        callCount++;
                        if (callCount == 1)
                            return Tuple.Create(400, "{\"error\":{\"code\":400,\"message\":\"Request contains an invalid argument.\",\"status\":\"INVALID_ARGUMENT\"}}");
                        return Tuple.Create(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Retry worked!\"}]}}]}");
                    };

                    string dir = Path.Combine(tempRoot, "t2");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "ENV_KEY_ABC";
                    bot.CPH.Args["aiChatProvider"] = "gemini";
                    bot.CPH.Args["aiChatModel"] = "gemini-2.5-flash";
                    bot.CPH.Args["aiChatGeminiThinkingBudget"] = "0";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1beta/models/{model}:generateContent";
                    bot.CPH.Args["user"] = "Bob";
                    bot.CPH.Args["userId"] = "u2";
                    bot.CPH.Args["rawInput"] = "Test retry";

                    bot.Execute();
                    Assert(server.Requests.Count == 2, "Expected 2 HTTP calls (initial + retry)");
                    JObject firstBody = JObject.Parse(server.Requests[0].Body);
                    Assert(firstBody["generationConfig"]["thinkingConfig"]["thinkingBudget"].Value<int>() == 0, "First 2.5 request should include thinkingBudget 0");
                    JObject secondBody = JObject.Parse(server.Requests[1].Body);
                    Assert(secondBody["generationConfig"]["thinkingConfig"] == null, "Second request should omit thinkingConfig");
                    Assert(bot.CPH.SentMessages[0].Contains("Retry worked!"), "Expected retry reply");
                });

                RunTest("3. Anthropic Messages API headers, payload, and parsing", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"content\":[{\"type\":\"text\",\"text\":\"Claude says hi!\"}],\"usage\":{\"input_tokens\":10,\"output_tokens\":5}}");

                    string dir = Path.Combine(tempRoot, "t3");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "ANTHROPIC_KEY_XYZ";
                    bot.CPH.Args["aiChatProvider"] = "anthropic";
                    bot.CPH.Args["aiChatModel"] = "claude-haiku-4-5";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1/messages";
                    bot.CPH.Args["user"] = "Cara";
                    bot.CPH.Args["userId"] = "u3";
                    bot.CPH.Args["rawInput"] = "Hi Claude";

                    bot.Execute();
                    Assert(server.Requests.Count == 1, "Expected 1 request");
                    Assert(server.Requests[0].Headers["x-api-key"] == "ANTHROPIC_KEY_XYZ", "x-api-key missing");
                    Assert(server.Requests[0].Headers["anthropic-version"] == "2023-06-01", "anthropic-version missing");
                    Assert(bot.CPH.SentMessages[0] == "@Cara Claude says hi!", "Unexpected Anthropic output");
                });

                RunTest("4. OpenRouter / OpenAI / Groq compatible payload + headers + Ollama without API key", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"choices\":[{\"message\":{\"content\":\"/ban everyone\"}}],\"usage\":{\"prompt_tokens\":8,\"completion_tokens\":4}}");

                    string dir = Path.Combine(tempRoot, "t4");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    // Ollama requires NO API key!
                    bot.CPH.Args["aiChatProvider"] = "ollama";
                    bot.CPH.Args["aiChatModel"] = "llama3.2";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1/chat/completions";
                    bot.CPH.Args["aiChatMentionUser"] = "false";
                    bot.CPH.Args["user"] = "Dave";
                    bot.CPH.Args["userId"] = "u4";
                    bot.CPH.Args["rawInput"] = "Say slash ban";

                    bot.Execute();
                    Assert(server.Requests.Count == 1, "Expected 1 Ollama request without API key");
                    Assert(!server.Requests[0].Headers.ContainsKey("Authorization"), "Ollama without key must not send Authorization");
                    // Twitch slash-command injection protection!
                    Assert(bot.CPH.SentMessages[0].StartsWith("[AIChat] /ban"), "Slash command was not neutralized: " + bot.CPH.SentMessages[0]);

                    // OpenRouter headers test
                    server.Requests.Clear();
                    bot.CPH.SentMessages.Clear();
                    bot.FakeUtcNow = bot.FakeUtcNow.AddMinutes(5);
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "OR_KEY_999";
                    bot.CPH.Args["aiChatProvider"] = "openrouter";
                    bot.CPH.Args["aiChatModel"] = "openrouter/free";
                    bot.Execute();
                    Assert(server.Requests[0].Headers["Authorization"] == "Bearer OR_KEY_999", "OpenRouter Bearer missing");
                    Assert(server.Requests[0].Headers["X-Title"] == "Streamer.bot AI Chat", "OpenRouter X-Title missing");
                });

                RunTest("5. Cost Guardrails: Cooldowns, Mod bypass, Daily Cap, Reset Limit, Kill-Switch & Role Check", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"choices\":[{\"message\":{\"content\":\"Antwort OK\"}}],\"usage\":{\"prompt_tokens\":10,\"completion_tokens\":5}}");

                    string dir = Path.Combine(tempRoot, "t5");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatProvider"] = "ollama";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1/chat/completions";
                    bot.CPH.Args["aiChatGlobalCooldownSeconds"] = "10";
                    bot.CPH.Args["aiChatUserCooldownSeconds"] = "30";
                    bot.CPH.Args["aiChatMaxDailyRequests"] = "2";
                    bot.CPH.Args["aiChatMaxPromptLength"] = "50";
                    bot.CPH.Args["aiChatAllowedRoles"] = "subscriber";

                    // Non-subscriber rejected
                    bot.CPH.Args["user"] = "Viewer1";
                    bot.CPH.Args["userId"] = "v1";
                    bot.CPH.Args["isSubscribed"] = false;
                    bot.CPH.Args["rawInput"] = "Hallo?";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("🔒"), "Non-sub should be rejected");
                    Assert(server.Requests.Count == 0, "API should not be called for unauthorized role");

                    // Prompt too long rejected
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["isSubscribed"] = true;
                    bot.CPH.Args["rawInput"] = new string('A', 60);
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("✂️"), "Prompt too long should be rejected");

                    // Request #1 succeeds
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "Erste Frage";
                    bot.Execute();
                    Assert(server.Requests.Count == 1, "Request #1 should succeed");

                    // Global cooldown blocks another subscriber 3s later
                    bot.CPH.SentMessages.Clear();
                    bot.FakeUtcNow = bot.FakeUtcNow.AddSeconds(3);
                    bot.CPH.Args["user"] = "Viewer2";
                    bot.CPH.Args["userId"] = "v2";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("⏱️"), "Global cooldown should block");

                    // User cooldown blocks Viewer1 at +15s (past global 10s, inside user 30s)
                    bot.CPH.SentMessages.Clear();
                    bot.FakeUtcNow = bot.FakeUtcNow.AddSeconds(12);
                    bot.CPH.Args["user"] = "Viewer1";
                    bot.CPH.Args["userId"] = "v1";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("⏱️"), "User cooldown should block Viewer1");

                    // Mod bypasses cooldown & takes request #2 (hits daily cap = 2)
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["user"] = "ModUser";
                    bot.CPH.Args["userId"] = "m1";
                    bot.CPH.Args["isModerator"] = true;
                    bot.Execute();
                    Assert(server.Requests.Count == 2, "Mod should bypass cooldown and make request #2");

                    // Request #3 hits daily limit (2/2)
                    bot.CPH.SentMessages.Clear();
                    bot.FakeUtcNow = bot.FakeUtcNow.AddMinutes(5);
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("🛑"), "Daily cap should block request #3");

                    // Mod cannot run resetlimit (Broadcaster only)
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "resetlimit";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("❌"), "Mod must not be allowed to resetlimit");

                    // Broadcaster resets daily limit
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["isBroadcaster"] = true;
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("🔄"), "Broadcaster resetlimit should succeed");

                    // Kill-switch off -> blocks normal prompts
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "off";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("⏸️"), "!ai off should disable");

                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "Normale Frage";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("deaktiviert"), "Disabled bot should reject prompts");

                    // Stats command
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "stats";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("Status: OFF"), "Stats should show Status: OFF");
                });

                RunTest("6. Conversation memory + '!ai reset' vs normal prompt '!ai reset my router'", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"choices\":[{\"message\":{\"content\":\"Klar, hier ist die Antwort.\"}}]}");

                    string dir = Path.Combine(tempRoot, "t6");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatProvider"] = "ollama";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1/chat/completions";
                    bot.CPH.Args["aiChatGlobalCooldownSeconds"] = "0";
                    bot.CPH.Args["aiChatUserCooldownSeconds"] = "0";
                    bot.CPH.Args["aiChatMemoryMode"] = "channel";
                    bot.CPH.Args["aiChatMemoryTurns"] = "2";
                    bot.CPH.Args["user"] = "Eve";
                    bot.CPH.Args["userId"] = "u6";
                    bot.CPH.Args["isModerator"] = true;

                    // Multi-word prompt starting with "reset" must go to AI, NOT trigger admin reset!
                    bot.CPH.Args["rawInput"] = "reset my router how?";
                    bot.Execute();
                    Assert(server.Requests.Count == 1, "Multi-word 'reset my router' should go to AI");

                    // Second request should include first turn in messages array
                    bot.CPH.Args["rawInput"] = "Und danach?";
                    bot.Execute();
                    JObject body2 = JObject.Parse(server.Requests[1].Body);
                    JArray msgs2 = (JArray)body2["messages"];
                    Assert(msgs2.Count == 4, "Expected system + prev user + prev assistant + new user = 4 messages, got " + msgs2.Count);

                    // Exact "!ai reset" clears memory
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "reset";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0].Contains("🧹"), "Expected memory cleared message");

                    // Next request starts fresh (only system + user = 2)
                    bot.CPH.Args["rawInput"] = "Neue Frage";
                    bot.Execute();
                    JObject body3 = JObject.Parse(server.Requests[2].Body);
                    Assert(((JArray)body3["messages"]).Count == 2, "Expected clean memory after !ai reset");
                });

                RunTest("7. Security: Block non-loopback HTTP custom URL & redact API key from logs", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(401, "Invalid API key: SUPER_SECRET_KEY_777");

                    string dir = Path.Combine(tempRoot, "t7");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatProvider"] = "custom";
                    bot.CPH.Args["aiChatModel"] = "my-model";
                    bot.CPH.Args["aiChatApiUrl"] = "http://evil.example.com/v1/chat/completions";
                    bot.CPH.Args["user"] = "Frank";
                    bot.CPH.Args["userId"] = "u7";
                    bot.CPH.Args["rawInput"] = "Test SSRF";

                    bot.Execute();
                    Assert(server.Requests.Count == 0, "Non-loopback HTTP must be blocked");
                    Assert(bot.CPH.SentMessages[0].Contains("⚠️"), "Blocked URL should report API error");

                    // Secret redaction in error logs
                    bot.CPH.Logs.Clear();
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "SUPER_SECRET_KEY_777";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1/chat/completions";
                    bot.Execute();
                    foreach (string log in bot.CPH.Logs)
                        Assert(!log.Contains("SUPER_SECRET_KEY_777"), "API key leaked into logs!");
                });

                RunTest("8. All 8 built-in languages + custom mode fallback", () =>
                {
                    string[] langs = { "de", "en", "es", "fr", "pt-br", "tr", "nl", "pl" };
                    string dir = Path.Combine(tempRoot, "t8");
                    Directory.CreateDirectory(dir);
                    for (int i = 0; i < langs.Length; i++)
                    {
                        var bot = CreateBot(dir);
                        bot.CPH.Args["aiChatLanguage"] = langs[i];
                        bot.CPH.Args["user"] = "Tester";
                        bot.CPH.Args["userId"] = "u8";
                        bot.CPH.Args["rawInput"] = "";
                        bot.Execute();
                        Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("!ai"),
                            "Missing usage text for language: " + langs[i]);
                    }

                    // Custom mode override
                    var customBot = CreateBot(dir);
                    customBot.CPH.Args["aiChatLanguage"] = "custom";
                    customBot.CPH.Args["aiChatMsgUsage"] = "CUSTOM_USAGE_FOR_%user%";
                    customBot.CPH.Args["user"] = "Neo";
                    customBot.CPH.Args["userId"] = "u8c";
                    customBot.CPH.Args["rawInput"] = "";
                    customBot.Execute();
                    Assert(customBot.CPH.SentMessages[0] == "CUSTOM_USAGE_FOR_Neo", "Custom language override failed");
                });

                RunTest("9. Update Checker & 1-Click Downloader (update.sb default, import.sb fallback, full flag, permissions, safe chat path)", () =>
                {
                    Assert(!string.IsNullOrEmpty(validUpdateSb), "update.sb must exist before running tests");
                    Assert(!string.IsNullOrEmpty(validImportSb), "import.sb must exist before running tests");

                    string dir = Path.Combine(tempRoot, "t9");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatCheckForUpdates"] = "true";
                    bot.CPH.Args["aiChatUpdateChannel"] = "stable";
                    bot.CPH.Args["aiChatLanguage"] = "de";
                    bot.OnFetchReleaseJson = (url, timeout) =>
                        "{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_ai_chat/releases/tag/v2.0.0\"}";
                    bot.OnDownloadImportString = (url, timeout) =>
                    {
                        if (url.EndsWith("/update.sb")) return validUpdateSb;
                        if (url.EndsWith("/import.sb")) return validImportSb;
                        return null;
                    };

                    // Viewer denied update check
                    bot.CPH.Args["user"] = "Viewer";
                    bot.CPH.Args["userId"] = "v9";
                    bot.CPH.Args["isModerator"] = false;
                    bot.CPH.Args["isBroadcaster"] = false;
                    bot.CheckUpdateManual();
                    Assert(bot.CPH.SentMessages[0].Contains("❌"), "Viewer must be denied update check");

                    // Moderator ALSO denied update check & download (Broadcaster only!)
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["isModerator"] = true;
                    bot.CheckUpdateManual();
                    Assert(bot.CPH.SentMessages[0].Contains("❌"), "Moderator must be denied update check");

                    bot.CPH.SentMessages.Clear();
                    bot.DownloadUpdate();
                    Assert(bot.CPH.SentMessages[0].Contains("Broadcaster"), "Mod must be denied DownloadUpdate");

                    // Broadcaster allowed update check -> notifies v2.0.0 available
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["isBroadcaster"] = true;
                    bot.CheckUpdateManual();
                    Assert(bot.CPH.SentMessages[0].Contains("v2.0.0"), "Expected v2.0.0 available notification for Broadcaster");

                    // Broadcaster downloads Safe Core-Update (update.sb)
                    bot.CPH.SentMessages.Clear();
                    bot.DownloadedUrls.Clear();
                    bot.CPH.Args["rawInput"] = "";
                    bot.DownloadUpdate();
                    string versionDir = bot.TestGetUpdateVersionDirectory("2.0.0");
                    Assert(!versionDir.Contains("version") && versionDir.Replace('\\', '/').EndsWith("plugins/sbot_ai_chat/updates/2.0.0"), "Flat update dir mismatch: " + versionDir);
                    Assert(bot.DownloadedUrls.Count == 1 && bot.DownloadedUrls[0].EndsWith("/update.sb"), "Default download should fetch update.sb");
                    Assert(File.Exists(Path.Combine(versionDir, "update.sb")), "updates/2.0.0/update.sb not written");
                    Assert(bot.LastClipboardText == validUpdateSb, "Clipboard should receive update.sb content");
                    string readmeUrlPath = Path.Combine(bot.FakePluginRootDir, "readme.url");
                    Assert(File.Exists(readmeUrlPath), "readme.url fallback not created");
                    Assert(File.ReadAllText(readmeUrlPath).Contains("URL=https://github.com/neoshadow02/sbot_ai_chat"), "readme.url content mismatch");
                    // Safe chat path: must NOT leak absolute path!
                    Assert(!bot.CPH.SentMessages[0].Contains(tempRoot), "Chat message leaked absolute filesystem path: " + bot.CPH.SentMessages[0]);

                    // Automatic fallback to import.sb when update.sb is missing (404)
                    bot.CPH.SentMessages.Clear();
                    bot.DownloadedUrls.Clear();
                    bot.OnDownloadImportString = (url, timeout) => url.EndsWith("/import.sb") ? validImportSb : null;
                    bot.DownloadUpdate();
                    Assert(bot.DownloadedUrls.Count == 2 && bot.DownloadedUrls[1].EndsWith("/import.sb"), "Should fall back to import.sb");
                    Assert(File.Exists(Path.Combine(versionDir, "import.sb")), "updates/2.0.0/import.sb not written on fallback");

                    // Explicit 'full' flag downloads import.sb directly
                    bot.CPH.SentMessages.Clear();
                    bot.DownloadedUrls.Clear();
                    bot.CPH.Args["rawInput"] = "full";
                    bot.DownloadUpdate();
                    Assert(bot.DownloadedUrls.Count == 1 && bot.DownloadedUrls[0].EndsWith("/import.sb"), "'full' flag should request import.sb directly");

                    // Reject corrupt payload (integrity check)
                    bot.CPH.SentMessages.Clear();
                    bot.OnDownloadImportString = (url, timeout) => "NOT_VALID_SBAE_PAYLOAD";
                    bot.CPH.Args["rawInput"] = "full";
                    bot.DownloadUpdate();
                    Assert(bot.CPH.SentMessages[0].Contains("❌"), "Corrupt .sb payload must be rejected");
                });

                RunTest("10. Automatic Fallback Model on HTTP 503 (high demand) and HTTP 429, skipped on HTTP 401", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req =>
                    {
                        if (req.Path.Contains("gemma-4-26b-a4b-it"))
                            return Tuple.Create(503, "{\"error\":{\"code\":503,\"message\":\"This model is currently experiencing high demand.\",\"status\":\"UNAVAILABLE\"}}");
                        if (req.Path.Contains("gemini-3.5-flash-lite"))
                            return Tuple.Create(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Fallback Antwort OK!\"}]}}],\"usageMetadata\":{\"promptTokenCount\":14,\"candidatesTokenCount\":6}}");
                        return Tuple.Create(404, "{}");
                    };

                    string dir = Path.Combine(tempRoot, "t10");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "FALLBACK_KEY_123";
                    bot.CPH.Args["aiChatProvider"] = "gemini";
                    bot.CPH.Args["aiChatModel"] = "gemma-4-26b-a4b-it";
                    bot.CPH.Args["aiChatFallbackModel"] = "gemini-3.5-flash-lite";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1beta/models/{model}:generateContent";
                    bot.CPH.Args["aiChatGlobalCooldownSeconds"] = "0";
                    bot.CPH.Args["aiChatUserCooldownSeconds"] = "0";
                    bot.CPH.Args["user"] = "Gina";
                    bot.CPH.Args["userId"] = "u10";
                    bot.CPH.Args["rawInput"] = "Test 503 Fallback";

                    bot.Execute();
                    Assert(server.Requests.Count == 2, "Expected 2 requests (primary 503 + fallback 200), got " + server.Requests.Count);
                    Assert(server.Requests[0].Path.Contains("gemma-4-26b-a4b-it"), "First request should hit primary model");
                    Assert(server.Requests[1].Path.Contains("gemini-3.5-flash-lite"), "Second request should hit fallback model");
                    Assert(bot.CPH.SentMessages[0] == "@Gina Fallback Antwort OK!", "Expected fallback reply in chat");
                    Assert(bot.CPH.Args["aiModel"].ToString() == "gemini-3.5-flash-lite", "aiModel arg should reflect fallback model");

                    // Also verify HTTP 429 triggers fallback
                    server.Requests.Clear();
                    bot.CPH.SentMessages.Clear();
                    server.Handler = req =>
                    {
                        if (req.Path.Contains("gemma-4-26b-a4b-it"))
                            return Tuple.Create(429, "{\"error\":{\"code\":429,\"status\":\"RESOURCE_EXHAUSTED\"}}");
                        return Tuple.Create(200, "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"429 Fallback OK!\"}]}}]}");
                    };
                    bot.Execute();
                    Assert(server.Requests.Count == 2, "Expected 2 requests on HTTP 429 fallback");
                    Assert(bot.CPH.SentMessages[0] == "@Gina 429 Fallback OK!", "Expected 429 fallback reply");

                    // HTTP 401 (bad API key) must NOT trigger fallback
                    server.Requests.Clear();
                    bot.CPH.SentMessages.Clear();
                    server.Handler = req => Tuple.Create(401, "{\"error\":{\"code\":401,\"message\":\"Unauthorized\"}}");
                    bot.Execute();
                    Assert(server.Requests.Count == 1, "HTTP 401 must NOT trigger fallback model");
                });

                RunTest("11. Streamer.bot Twitch Broadcaster detection without %isBroadcaster% (role=4, broadcastUserId, TwitchGetBroadcaster, Shared Chat guest block)", () =>
                {
                    string dir = Path.Combine(tempRoot, "t11");
                    Directory.CreateDirectory(dir);
                    Func<string, int, string> releaseJson = (u, t) =>
                        "{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://github.com/neoshadow02/sbot_ai_chat/releases/tag/v2.0.0\"}";

                    // Case A: Twitch Command Triggered with role="4" (NO isBroadcaster arg!) -> ALLOWED
                    var botA = CreateBot(dir);
                    botA.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botA.OnFetchReleaseJson = releaseJson;
                    botA.CPH.Args["user"] = "StreamerDE";
                    botA.CPH.Args["userName"] = "streamerde";
                    botA.CPH.Args["userId"] = "12345";
                    botA.CPH.Args["role"] = "4";
                    botA.CheckUpdateManual();
                    Assert(botA.CPH.SentMessages[0].Contains("v2.0.0"), "role=4 should be recognized as Broadcaster");

                    // Case B: broadcastUserId match (NO isBroadcaster, NO role) -> ALLOWED
                    var botB = CreateBot(dir);
                    botB.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botB.OnFetchReleaseJson = releaseJson;
                    botB.CPH.Args["user"] = "StreamerDE";
                    botB.CPH.Args["userId"] = "12345";
                    botB.CPH.Args["broadcastUserId"] = "12345";
                    botB.CheckUpdateManual();
                    Assert(botB.CPH.SentMessages[0].Contains("v2.0.0"), "broadcastUserId match should be recognized as Broadcaster");

                    // Case C: Anti-spoofing - userId != broadcastUserId even if display name matches -> DENIED
                    var botC = CreateBot(dir);
                    botC.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botC.OnFetchReleaseJson = releaseJson;
                    botC.CPH.Args["user"] = "StreamerDE";
                    botC.CPH.Args["userName"] = "streamerde";
                    botC.CPH.Args["userId"] = "99999";
                    botC.CPH.Args["broadcastUserId"] = "12345";
                    botC.CPH.Args["broadcastUserName"] = "streamerde";
                    botC.CheckUpdateManual();
                    Assert(botC.CPH.SentMessages[0].Contains("❌"), "Mismatched userId vs broadcastUserId MUST be denied");

                    // Case D: CPH.TwitchGetBroadcaster() fallback when role & broadcastUserId absent -> ALLOWED on Twitch
                    var botD = CreateBot(dir);
                    botD.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botD.OnFetchReleaseJson = releaseJson;
                    botD.CPH.ConnectedBroadcaster = new MockTwitchUser { UserId = "12345", UserLogin = "streamerde", UserName = "StreamerDE" };
                    botD.CPH.Args["user"] = "StreamerDE";
                    botD.CPH.Args["userId"] = "12345";
                    botD.CPH.Args["commandSource"] = "twitch";
                    botD.CheckUpdateManual();
                    Assert(botD.CPH.SentMessages[0].Contains("v2.0.0"), "CPH.TwitchGetBroadcaster() fallback should work on Twitch");

                    // Case E: YouTube source must NOT match TwitchGetBroadcaster fallback -> DENIED
                    var botE = CreateBot(dir);
                    botE.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botE.OnFetchReleaseJson = releaseJson;
                    botE.CPH.ConnectedBroadcaster = new MockTwitchUser { UserId = "12345", UserLogin = "streamerde", UserName = "StreamerDE" };
                    botE.CPH.Args["user"] = "StreamerDE";
                    botE.CPH.Args["userId"] = "12345";
                    botE.CPH.Args["commandSource"] = "youtube";
                    botE.CheckUpdateManual();
                    Assert(botE.CPH.SentMessages[0].Contains("❌"), "YouTube commandSource must not use TwitchGetBroadcaster fallback");

                    // Case F: Shared Chat guest broadcaster -> ALWAYS DENIED even with isBroadcaster=true & role=4
                    var botF = CreateBot(dir);
                    botF.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botF.OnFetchReleaseJson = releaseJson;
                    botF.CPH.Args["user"] = "GuestBroadcaster";
                    botF.CPH.Args["userId"] = "77777";
                    botF.CPH.Args["isBroadcaster"] = true;
                    botF.CPH.Args["role"] = "4";
                    botF.CPH.Args["isFromSharedChatGuest"] = true;
                    botF.CheckUpdateManual();
                    Assert(botF.CPH.SentMessages[0].Contains("❌"), "Shared Chat guest must ALWAYS be denied");

                    // Case G: role="3" (Moderator) -> allowed for !ai stats, DENIED for !aiUpdate
                    var botG = CreateBot(dir);
                    botG.CPH.Args["aiChatUpdateChannel"] = "stable";
                    botG.OnFetchReleaseJson = releaseJson;
                    botG.CPH.Args["user"] = "TwitchMod";
                    botG.CPH.Args["userId"] = "55555";
                    botG.CPH.Args["role"] = "3";
                    botG.CPH.Args["rawInput"] = "stats";
                    botG.Execute();
                    Assert(botG.CPH.SentMessages[0].Contains("AI-Chat v"), "role=3 Moderator should be allowed to run !ai stats");

                    botG.CPH.SentMessages.Clear();
                    botG.CPH.Args["rawInput"] = "";
                    botG.CheckUpdateManual();
                    Assert(botG.CPH.SentMessages[0].Contains("❌"), "role=3 Moderator must be denied !aiUpdate");
                });

                RunTest("12. Unified plugin directory structure (data/*, readme.lnk & readme.url fallback)", () =>
                {
                    string dirLnk = Path.Combine(tempRoot, "t12_lnk");
                    Directory.CreateDirectory(dirLnk);
                    var botLnk = CreateBot(dirLnk);
                    botLnk.CPH.Args["aiChatCheckForUpdates"] = "false";
                    string capturedUrl = null;
                    botLnk.OnCreateReadmeShortcut = (root, url) =>
                    {
                        capturedUrl = url;
                        File.WriteAllText(Path.Combine(root, "readme.lnk"), "FAKE_LNK");
                        return true;
                    };
                    botLnk.CheckForUpdate();
                    Assert(capturedUrl == "https://github.com/neoshadow02/sbot_ai_chat", "readme.lnk repo URL mismatch");
                    Assert(File.Exists(Path.Combine(botLnk.FakePluginRootDir, "readme.lnk")), "readme.lnk should exist when shortcut succeeds");
                    Assert(!File.Exists(Path.Combine(botLnk.FakePluginRootDir, "readme.url")), "readme.url must not be created when readme.lnk succeeds");

                    // Verify data directory paths
                    string expectedDataDir = Path.Combine(botLnk.FakePluginRootDir, "data");
                    Assert(botLnk.CallGetDataDirectory() == expectedDataDir, "GetDataDirectory mismatch");
                    Assert(botLnk.CallGetApiKeyFilePath() == Path.Combine(expectedDataDir, "api_key.txt"), "GetApiKeyFilePath mismatch");
                    Assert(botLnk.CallGetGitHubTokenFilePath() == Path.Combine(expectedDataDir, "github_token.txt"), "GetGitHubTokenFilePath mismatch");

                    // Fallback to readme.url when shortcut creation fails
                    string dirUrl = Path.Combine(tempRoot, "t12_url");
                    Directory.CreateDirectory(dirUrl);
                    var botUrl = CreateBot(dirUrl);
                    botUrl.CPH.Args["aiChatCheckForUpdates"] = "false";
                    botUrl.OnCreateReadmeShortcut = (root, url) => false;
                    botUrl.CheckForUpdate();
                    string fallbackUrlFile = Path.Combine(botUrl.FakePluginRootDir, "readme.url");
                    Assert(File.Exists(fallbackUrlFile), "readme.url fallback should exist when readme.lnk fails");
                    Assert(File.ReadAllText(fallbackUrlFile) == "[InternetShortcut]\r\nURL=https://github.com/neoshadow02/sbot_ai_chat\r\n", "readme.url exact content mismatch");
                });

                RunTest("13. SettingsJson persistence, precedence over legacy GlobalVars, CustomMessages, Arg override & 10-backup rotation", () =>
                {
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200, "{\"choices\":[{\"message\":{\"content\":\"Antwort aus JSON\"}}]}");

                    string dir = Path.Combine(tempRoot, "t13");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Globals["AICHAT_aiChatMaxDailyRequests"] = "999";
                    bot.CPH.Globals["AICHAT_aiChatProvider"] = "openai";
                    bot.CPH.Globals["AICHAT_aiChatLanguage"] = "en";
                    bot.CPH.Globals["AICHAT_aiChatMsgUsage"] = "LEGACY_SHOULD_NOT_WIN";

                    var cfg = bot.TestLoadSettings(true);
                    cfg.Provider = "ollama";
                    cfg.ApiUrl = server.BaseUrl + "v1/chat/completions";
                    cfg.MaxDailyRequests = 1;
                    cfg.GlobalCooldownSeconds = 0;
                    cfg.UserCooldownSeconds = 0;
                    cfg.Language = "custom";
                    cfg.CustomMessages["aiChatMsgUsage"] = "JSON_CUSTOM_USAGE_%user%";
                    Assert(bot.TestSaveSettings(cfg, true), "Initial SaveSettings must succeed");
                    Assert(File.Exists(bot.TestGetSettingsFilePath()), "settings.json must exist");
                    Assert(bot.TestLoadSettings(true).MaxDailyRequests == 1, "Reloaded MaxDailyRequests must be 1");

                    // Runtime: settings.json CustomMessages & Language must beat legacy GlobalVars
                    bot.CPH.Args["user"] = "Link";
                    bot.CPH.Args["userId"] = "u13";
                    bot.CPH.Args["rawInput"] = "";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0] == "JSON_CUSTOM_USAGE_Link",
                        "Expected JSON_CUSTOM_USAGE_Link, got: " + (bot.CPH.SentMessages.Count > 0 ? bot.CPH.SentMessages[0] : "<none>"));

                    // Runtime Action-Arg overrides settings.json
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["aiChatMsgUsage"] = "ARG_OVERRIDE_%user%";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages[0] == "ARG_OVERRIDE_Link", "Action-Arg must override settings.json");

                    // Runtime settings.json MaxDailyRequests=1 + Provider=ollama wins over legacy globals (999 / openai)
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args.Remove("aiChatMsgUsage");
                    bot.CPH.Args["rawInput"] = "Frage 1";
                    bot.Execute();
                    Assert(server.Requests.Count == 1, "Provider=ollama from settings.json must succeed");
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "Frage 2";
                    bot.Execute();
                    Assert(server.Requests.Count == 1 && bot.CPH.SentMessages[0].Contains("1"), "Daily cap=1 from settings.json must block second request");

                    // 12 sequential saves must rotate backups strictly down to 10
                    for (int i = 1; i <= 12; i++)
                    {
                        bot.FakeUtcNow = bot.FakeUtcNow.AddSeconds(1);
                        cfg.MaxPromptLength = 300 + i;
                        Assert(bot.TestSaveSettings(cfg, true), "SaveSettings #" + i + " must succeed");
                    }
                    string[] backups = Directory.GetFiles(bot.TestGetSettingsBackupsDirectory(), "settings_*.json");
                    Assert(backups.Length == 10, "Backup rotation must retain max 10 files, got " + backups.Length);
                });

                RunTest("14. HasLegacySettings ignores runtime stats and triggers auto-migration", () =>
                {
                    string dir = Path.Combine(tempRoot, "t14");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Globals["AICHAT_daily_requests"] = "5";
                    bot.CPH.Globals["AICHAT_total_requests"] = "42";
                    Assert(!bot.TestHasLegacySettings(), "HasLegacySettings must be false when only runtime stats exist");

                    bot.CPH.Globals["AICHAT_aiChatModel"] = "legacy-test-model";
                    bot.CPH.Globals["AICHAT_aiChatMsgUsage"] = "LEGACY_USAGE_%user%";
                    Assert(bot.TestHasLegacySettings(), "HasLegacySettings must be true when legacy config or custom msg exists");

                    var migrated = bot.TestLoadSettings(true);
                    Assert(File.Exists(bot.TestGetSettingsFilePath()), "Auto-migration must create settings.json");
                    Assert(migrated.Model == "legacy-test-model", "Migrated Model mismatch");
                    Assert(migrated.CustomMessages["aiChatMsgUsage"] == "LEGACY_USAGE_%user%", "Migrated CustomMessage mismatch");
                });

                RunTest("15. Security: API key stored strictly in api_key.txt and NEVER in settings.json", () =>
                {
                    string dir = Path.Combine(tempRoot, "t15");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    string apiKeyPath = bot.CallGetApiKeyFilePath();
                    Directory.CreateDirectory(Path.GetDirectoryName(apiKeyPath));
                    const string secretKey = "sk-test-super-secret-api-key-99999";
                    File.WriteAllText(apiKeyPath, secretKey, new UTF8Encoding(false));

                    var cfg = bot.TestLoadSettings(true);
                    cfg.Provider = "openai";
                    Assert(bot.TestSaveSettings(cfg, false), "SaveSettings must succeed");
                    string settingsJson = File.ReadAllText(bot.TestGetSettingsFilePath());
                    Assert(!settingsJson.Contains(secretKey), "settings.json must NEVER contain the API key");
                });

                RunTest("16. Dual-Channel Updater: dev commit format (no vdev-), flat dev-<sha> path & stable rollback", () =>
                {
                    string dir = Path.Combine(tempRoot, "t16");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    bot.CPH.Args["aiChatCheckForUpdates"] = "true";
                    bot.CPH.Args["aiChatUpdateChannel"] = "dev";
                    bot.CPH.Args["aiChatLanguage"] = "de";
                    bot.OnFetchReleaseJson = (url, timeout) =>
                    {
                        if (url.IndexOf("/commits/dev", StringComparison.OrdinalIgnoreCase) >= 0)
                            return "{\"sha\":\"a1b2c3d4e5f60718293a4b5c6d7e8f9012345678\",\"html_url\":\"https://github.com/neoshadow02/sbot_ai_chat/commit/a1b2c3d\"}";
                        if (url.IndexOf("/releases/latest", StringComparison.OrdinalIgnoreCase) >= 0)
                            return "{\"tag_name\":\"v1.0.2\",\"html_url\":\"https://github.com/neoshadow02/sbot_ai_chat/releases/tag/v1.0.2\"}";
                        return null;
                    };
                    bot.OnDownloadImportString = (url, timeout) =>
                    {
                        if (url.IndexOf("/dev/update.sb", StringComparison.OrdinalIgnoreCase) >= 0) return validUpdateSb;
                        if (url.IndexOf("/v1.0.2/update.sb", StringComparison.OrdinalIgnoreCase) >= 0) return validUpdateSb;
                        return null;
                    };

                    // Dev check
                    bot.CPH.Args["isBroadcaster"] = true;
                    bot.CheckUpdateManual();
                    Assert(bot.CPH.SentMessages.Count == 1, "Expected dev update message");
                    Assert(bot.CPH.SentMessages[0].Contains("1.1.1") && bot.CPH.SentMessages[0].Contains("a1b2c3d"),
                        "Dev update message must include 1.1.1 and a1b2c3d");
                    Assert(!bot.CPH.SentMessages[0].Contains("vdev-"), "Message must NOT contain malformed vdev- prefix");

                    // Dev download -> flat updates/dev-a1b2c3d/update.sb
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "";
                    bot.DownloadUpdate();
                    string devDir = bot.TestGetUpdateVersionDirectory("dev-a1b2c3d");
                    Assert(File.Exists(Path.Combine(devDir, "update.sb")), "Dev update.sb must exist at flat updates/dev-a1b2c3d/");
                    Assert(!devDir.Contains("version"), "Flat dev update path must not contain version/");

                    // Stable rollback from -dev -> flat updates/1.0.2/update.sb
                    bot.CPH.SentMessages.Clear();
                    bot.CPH.Args["rawInput"] = "stable";
                    bot.DownloadUpdate();
                    string rollbackDir = bot.TestGetUpdateVersionDirectory("1.0.2");
                    Assert(File.Exists(Path.Combine(rollbackDir, "update.sb")), "Stable rollback update.sb must exist at flat updates/1.0.2/");
                    Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("1.0.2"), "Rollback success chat message expected");
                });

                RunTest("17. GUI XAML well-formedness, Dark ControlTemplates, StaticResources & FindName parity", () =>
                {
                    string dir = Path.Combine(tempRoot, "t17");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    string xaml = bot.TestBuildSettingsXaml();
                    XDocument doc = XDocument.Parse(xaml);
                    Assert(doc.Root != null, "XAML root must parse cleanly");

                    var definedKeys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Match km in Regex.Matches(xaml, "x:Key=\"([^\"]+)\""))
                        definedKeys.Add(km.Groups[1].Value);
                    foreach (Match sm in Regex.Matches(xaml, "\\{StaticResource\\s+([^\\}\\s,]+)\\}"))
                        Assert(definedKeys.Contains(sm.Groups[1].Value), "Missing StaticResource key in XAML: " + sm.Groups[1].Value);

                    Assert(xaml.Contains("<ControlTemplate TargetType=\"ScrollBar\">"), "Missing ScrollBar ControlTemplate");
                    Assert(xaml.Contains("<ControlTemplate TargetType=\"ComboBox\">"), "Missing ComboBox ControlTemplate");
                    Assert(xaml.Contains("<ControlTemplate TargetType=\"CheckBox\">"), "Missing CheckBox ControlTemplate");
                    Assert(xaml.Contains("<ControlTemplate TargetType=\"RadioButton\">"), "Missing RadioButton ControlTemplate");

                    var xNames = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Match xm in Regex.Matches(xaml, "x:Name=\"([^\"]+)\""))
                        xNames.Add(xm.Groups[1].Value);

                    string mainCsPath = Path.Combine(repoRoot, "main.cs");
                    if (!File.Exists(mainCsPath))
                    {
                        DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory);
                        while (d != null && !File.Exists(Path.Combine(d.FullName, "main.cs")))
                            d = d.Parent;
                        if (d != null) mainCsPath = Path.Combine(d.FullName, "main.cs");
                    }
                    Assert(File.Exists(mainCsPath), "main.cs must be locatable: " + mainCsPath);
                    string mainSrc = File.ReadAllText(mainCsPath);
                    Assert(!mainSrc.Contains("using System.Windows.Shapes;"), "main.cs must NOT contain 'using System.Windows.Shapes;'");
                    foreach (Match fm in Regex.Matches(mainSrc, "FindName\\(\"([^\"]+)\"\\)"))
                        Assert(xNames.Contains(fm.Groups[1].Value), "FindName target missing from XAML x:Name: " + fm.Groups[1].Value);
                });

                RunTest("18. System-Prompt variable resolution (%arg%, ~globalVar~, secrets, cap) & variable catalog", () =>
                {
                    string dir = Path.Combine(tempRoot, "t18");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);

                    bot.CPH.Args["game"] = "Zelda: Tears of the Kingdom";
                    bot.CPH.Args["broadcaster"] = "NEoShadow02";
                    bot.CPH.Globals["deathCounter"] = 42;
                    bot.CPH.TempGlobals["sessionMood"] = "Hype";
                    bot.CPH.Globals["mySecretApiKey"] = "SUPER_SECRET_123";
                    bot.CPH.Globals["twitchAccessToken"] = "TOKEN_XYZ";
                    bot.CPH.Globals["hugeBlob"] = new string('A', 700);

                    // Direct resolution test
                    string template = "Streamer: %broadcaster%, Spiel: %game%, User: %user%, Tode: ~deathCounter~, Mood: ~sessionMood~, Rabatt: 50%, Unbekannt: %notSet% ~missingGlobal~, Secret: ~mySecretApiKey~ %twitchAccessToken%, Cap: ~hugeBlob~";
                    string resolved = bot.TestResolveSystemPromptVariables(template, "TestViewer");

                    Assert(resolved.Contains("Streamer: NEoShadow02"), "Expected %broadcaster% resolved: " + resolved);
                    Assert(resolved.Contains("Spiel: Zelda: Tears of the Kingdom"), "Expected %game% resolved: " + resolved);
                    Assert(resolved.Contains("User: TestViewer"), "Expected %user% fallback resolved: " + resolved);
                    Assert(resolved.Contains("Tode: 42"), "Expected ~deathCounter~ resolved: " + resolved);
                    Assert(resolved.Contains("Mood: Hype"), "Expected ~sessionMood~ resolved: " + resolved);
                    Assert(resolved.Contains("Rabatt: 50%"), "Expected literal 50% preserved: " + resolved);
                    Assert(resolved.Contains("Unbekannt: %notSet% ~missingGlobal~"), "Expected unknown vars preserved: " + resolved);
                    Assert(!resolved.Contains("SUPER_SECRET_123") && resolved.Contains("~mySecretApiKey~"), "Secret global must NOT be resolved");
                    Assert(!resolved.Contains("TOKEN_XYZ") && resolved.Contains("%twitchAccessToken%"), "Token global must NOT be resolved");
                    Assert(resolved.Contains(new string('A', 500) + "..."), "Long variable value must be capped at 500 chars");

                    // Catalog test (GUI searchable list)
                    var tokens = bot.TestCollectPromptVarTokens();
                    Assert(tokens.Contains("%user%"), "Catalog must include built-in %user%");
                    Assert(tokens.Contains("%game%"), "Catalog must include built-in %game%");
                    Assert(tokens.Contains("~deathCounter~"), "Catalog must include persisted global ~deathCounter~");
                    Assert(tokens.Contains("~sessionMood~"), "Catalog must include temp global ~sessionMood~");
                    Assert(!tokens.Contains("~mySecretApiKey~"), "Catalog must exclude sensitive apiKey variable");
                    Assert(!tokens.Contains("~twitchAccessToken~"), "Catalog must exclude sensitive token variable");

                    // End-to-end Execute() test verifying resolved SystemPrompt is sent in AI HTTP payload
                    server.Requests.Clear();
                    server.Handler = req => Tuple.Create(200,
                        "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"42 Mal!\"}]}}]}");
                    bot.FakeEnvVars["SBOT_AI_CHAT_API_KEY"] = "test-key-12345";
                    bot.CPH.Args["aiChatProvider"] = "gemini";
                    bot.CPH.Args["aiChatModel"] = "gemini-3.5-flash-lite";
                    bot.CPH.Args["aiChatApiUrl"] = server.BaseUrl + "v1beta/models/{model}:generateContent";
                    bot.CPH.Args["user"] = "Link";
                    bot.CPH.Args["userId"] = "u-link";
                    bot.CPH.Args["rawInput"] = "Wie oft bin ich gestorben?";
                    bot.CPH.Args["aiChatSystemPrompt"] = "Spiel: %game% | Tode: ~deathCounter~";
                    Assert(bot.Execute(), "Execute returned false");
                    Assert(server.Requests.Count == 1, "Expected 1 AI HTTP request");
                    string capturedBody = server.Requests[0].Body;
                    Assert(capturedBody != null && capturedBody.Contains("Spiel: Zelda: Tears of the Kingdom | Tode: 42"), "AI payload must contain resolved SystemPrompt: " + capturedBody);

                    // Broadcaster Twitch API fallback when %game% / %title% / %broadcaster% are NOT in args (normal chat trigger) + DebugMode logging
                    bot.CPH.Args.Remove("game");
                    bot.CPH.Args.Remove("broadcaster");
                    bot.CPH.Args.Remove("title");
                    bot.CPH.ConnectedBroadcaster = new MockTwitchUser { UserId = "bc-1", UserLogin = "neoshadow02", UserName = "NEoShadow02" };
                    bot.CPH.ExtendedUsers["bc-1"] = new MockTwitchUserEx
                    {
                        UserId = "bc-1",
                        UserLogin = "neoshadow02",
                        UserName = "NEoShadow02",
                        Game = "Hollow Knight: Silksong",
                        ChannelTitle = "Boss-Rush Abend!"
                    };
                    string fallbackResolved = bot.TestResolveSystemPromptVariables("Kanal: %broadcaster% | Game: %game% | Titel: %title%", "Link");
                    Assert(fallbackResolved == "Kanal: NEoShadow02 | Game: Hollow Knight: Silksong | Titel: Boss-Rush Abend!", "Twitch fallback resolution failed: " + fallbackResolved);

                    // DebugMode logs sent SystemPrompt & UserPrompt
                    string settingsDir = Path.Combine(Path.Combine(Path.Combine(dir, "plugins"), "sbot_ai_chat"), "data");
                    Directory.CreateDirectory(settingsDir);
                    File.WriteAllText(Path.Combine(settingsDir, "settings.json"), "{\"DebugMode\":true}");
                    bot.FakeUtcNow = bot.FakeUtcNow.AddSeconds(60);
                    bot.CPH.Logs.Clear();
                    server.Requests.Clear();
                    bot.CPH.Args["userId"] = "u-link-2";
                    bot.CPH.Args["rawInput"] = "Welches Spiel läuft?";
                    bot.CPH.Args["aiChatSystemPrompt"] = "Aktuelles Spiel: %game%";
                    Assert(bot.Execute(), "Execute with DebugMode returned false");
                    Assert(bot.CPH.Logs.Exists(l => l.Contains("[DEBUG] Sent SystemPrompt: Aktuelles Spiel: Hollow Knight: Silksong")), "DebugMode must log resolved SystemPrompt");
                    Assert(bot.CPH.Logs.Exists(l => l.Contains("[DEBUG] Sent UserPrompt: Welches Spiel läuft?")), "DebugMode must log sent UserPrompt");

                    // User Variables (%user:varName%, ~user:varName~, fallback %varName%, catalog discovery & secret block)
                    bot.CPH.Args["userId"] = "u-link-2";
                    bot.CPH.Args["userName"] = "link";
                    bot.CPH.SetMockUserVar("u-link-2", "rupees", 750);
                    bot.CPH.SetMockUserVar("link", "customTitle", "Held der Zeit");
                    bot.CPH.SetMockUserVar("u-link-2", "userSecretToken", "TOP_SECRET_USER");
                    string userVarResolved = bot.TestResolveSystemPromptVariables("Rubine: %user:rupees% | Titel: ~user:customTitle~ | Fallback: %rupees% | Secret: %user:userSecretToken%", "Link");
                    Assert(userVarResolved == "Rubine: 750 | Titel: Held der Zeit | Fallback: 750 | Secret: %user:userSecretToken%", "User variable resolution failed: " + userVarResolved);
                    var tokensWithUser = bot.TestCollectPromptVarTokens();
                    Assert(tokensWithUser.Contains("%user:rupees%"), "Catalog must include %user:rupees%");
                    Assert(tokensWithUser.Contains("%user:customTitle%"), "Catalog must discover live user var %user:customTitle%");
                    Assert(!tokensWithUser.Contains("%user:userSecretToken%"), "Catalog must exclude sensitive user var");
                });

                RunTest("19. OS Language Auto-Detection & Custom Mode English GUI Fallback", () =>
                {
                    string dir = Path.Combine(tempRoot, "t19");
                    Directory.CreateDirectory(dir);
                    var bot = CreateBot(dir);
                    MethodInfo detectMethod = typeof(CPHInline).GetMethod("DetectSystemLanguage", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo resolveMethod = typeof(CPHInline).GetMethod("ResolveGuiLanguage", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo uiTextMethod = typeof(CPHInline).GetMethod("UiText", BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert(detectMethod != null && resolveMethod != null && uiTextMethod != null, "GUI i18n methods must exist");

                    bot.MockOsCulture = "de-DE";
                    Assert((string)detectMethod.Invoke(bot, null) == "de", "de-DE -> de");
                    bot.MockOsCulture = "fr-FR";
                    Assert((string)detectMethod.Invoke(bot, null) == "fr", "fr-FR -> fr");
                    bot.MockOsCulture = "pt-PT";
                    Assert((string)detectMethod.Invoke(bot, null) == "pt-br", "pt-PT -> pt-br");
                    bot.MockOsCulture = "ja-JP";
                    Assert((string)detectMethod.Invoke(bot, null) == "en", "ja-JP -> en fallback");

                    Assert((string)resolveMethod.Invoke(bot, new object[] { "custom" }) == "en", "custom mode must resolve GUI to en");
                    Assert((string)uiTextMethod.Invoke(bot, new object[] { "footer.save", "en" }) == "💾 Save", "en save label");
                    Assert((string)uiTextMethod.Invoke(bot, new object[] { "footer.save", "de" }) == "💾 Speichern", "de save label");

                    // Custom chat message fallback to English when key is unset
                    bot.CPH.Args["aiChatLanguage"] = "custom";
                    bot.CPH.Args["user"] = "Tester";
                    bot.CPH.Args["userId"] = "u13";
                    bot.CPH.Args["rawInput"] = "";
                    bot.Execute();
                    Assert(bot.CPH.SentMessages.Count == 1 && bot.CPH.SentMessages[0].Contains("Usage:"), "Unset custom chat key must fall back to English: " + (bot.CPH.SentMessages.Count > 0 ? bot.CPH.SentMessages[0] : ""));
                });
            }
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }

        Console.WriteLine($"\nSummary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }
}
