// =============================================================================
// Streamer.bot Extension: AI Chat (!ai)
// Repository: https://github.com/neoshadow02/sbot_ai_chat
// Author: NEoShadow02
// Compatible with: C# 7.3 / .NET Framework 4.8 (Streamer.bot v0.2.4+ / v1.0+)
// Required References:
//   mscorlib.dll, System.dll, System.Core.dll, .\Newtonsoft.Json.dll,
//   WPF\PresentationFramework.dll, WPF\PresentationCore.dll, WPF\WindowsBase.dll, System.Xaml.dll
//
// Features:
// - Native WPF + XAML Dark-Mode Settings GUI (STA-Thread, DWM Dark Titlebar,
//   JSON Persistence in plugins\sbot_ai_chat\data\settings.json + 10-Backup Rotation)
// - Multi-Provider AI Support: Google Gemini (native), OpenAI, Anthropic Claude,
//   OpenRouter, Groq, Local Ollama, and any Custom OpenAI-compatible API
// - Built-in Cost-Protection Guardrails: Daily Request Cap, Global & User
//   Cooldowns, Max Prompt Length, Max Output Tokens, Gemini Thinking-Budget
//   Control, Token Usage Stats, Kill-Switch (!ai on/off), Role Permissions
// - Secure API Key Loading: Separate file (plugins\sbot_ai_chat\data\api_key.txt) or Env Var
//   (SBOT_AI_CHAT_API_KEY); never stored in settings.json or exported in import.sb/update.sb
// - 8 Built-in Languages (de, en, es, fr, pt-br, tr, nl, pl) + custom mode with Live Preview
// - Hardened Dual-Channel GitHub Update Checker (stable/dev + Rollback) & Changelog Viewer
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    // -------------------------------------------------------------------------
    // PROJECT & UPDATE CONSTANTS
    // -------------------------------------------------------------------------
    private const string ScriptVersion = "1.2.1";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_ai_chat";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevCommitUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits/dev";
    private const string GitHubDevCommitsListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/commits?sha=dev&per_page=25";
    private const string GitHubReleasesListUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases?per_page=15";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubDevBranchUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/tree/dev";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";
    private const bool RequireSha256Verification = true; // Strict supply-chain integrity check against SHA256SUMS
    private const string Sha256SumsFileName = "SHA256SUMS";
    private const int MaxSha256SumsBytes = 64 * 1024;

    private const string LogTag = "[AIChat]";
    private const string GlobalPrefix = "sbot_ai_chat_";
    private const string LegacyGlobalPrefix = "AICHAT_";
    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginDataFolderName = "data";
    private const string PluginBackupsFolderName = "backups";
    private const string SettingsFileName = "settings.json";
    private const int MaxSettingsBackups = 10;
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string ApiKeyFileName = "api_key.txt";
    private const string ApiKeyEnvVar = "SBOT_AI_CHAT_API_KEY";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_AI_CHAT_GITHUB_TOKEN";

    // Limits & Timeouts
    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 8000;
    private const int UpdateDownloadTimeoutMs = 15000;
    private const int MaxChatMessageLength = 490;
    private const int MaxAiResponseBytes = 512 * 1024;              // 512 KB
    private const int MaxReleaseJsonBytes = 512 * 1024;             // 512 KB
    private const int MaxChangelogJsonBytes = 512 * 1024;           // 512 KB
    private const int MaxImportDownloadBytes = 2 * 1024 * 1024;     // 2 MB
    private const int MaxImportDecompressedBytes = 4 * 1024 * 1024; // 4 MB (zip-bomb protection)
    private const int MaxMemoryTurnsHardCap = 20;
    private const int MaxPromptLengthHardCap = 1000;
    private const int MaxOutputTokensHardCap = 2048;
    private const int MaxChatMessagesHardCap = 2;
    private const int MaxTrackedUserCooldowns = 500;
    private const int MaxTrackedUserMemories = 200;

    // Default Configuration Values
    private const string DefaultProvider = "gemini";
    private const string DefaultGeminiModel = "gemini-3.5-flash-lite";
    private const string DefaultOpenAiModel = "gpt-4.1-mini";
    private const string DefaultAnthropicModel = "claude-haiku-4-5";
    private const string DefaultOpenRouterModel = "openrouter/free";
    private const string DefaultGroqModel = "llama-3.3-70b-versatile";
    private const string DefaultOllamaModel = "llama3.2";
    private const string DefaultSystemPrompt =
        "Du bist ein hilfreicher, lockerer Twitch-Chat-Assistent. Antworte kurz und prägnant in maximal 1-2 Sätzen (unter 350 Zeichen), ohne Markdown-Formatierung, ohne Listen und ohne Twitch-Slash-Befehle. Antworte in der Sprache der Frage.";

    // Global Variable Keys - Settings
    private const string VarLanguage = GlobalPrefix + "aiChatLanguage";
    private const string VarProvider = GlobalPrefix + "aiChatProvider";
    private const string VarModel = GlobalPrefix + "aiChatModel";
    private const string VarFallbackModel = GlobalPrefix + "aiChatFallbackModel";
    private const string VarApiUrl = GlobalPrefix + "aiChatApiUrl";
    private const string VarAllowInsecureLocalHttp = GlobalPrefix + "aiChatAllowInsecureLocalHttp";
    private const string VarSystemPrompt = GlobalPrefix + "aiChatSystemPrompt";
    private const string VarTemperature = GlobalPrefix + "aiChatTemperature";
    private const string VarMaxOutputTokens = GlobalPrefix + "aiChatMaxOutputTokens";
    private const string VarGeminiThinkingBudget = GlobalPrefix + "aiChatGeminiThinkingBudget";
    private const string VarMemoryMode = GlobalPrefix + "aiChatMemoryMode";
    private const string VarMemoryTurns = GlobalPrefix + "aiChatMemoryTurns";
    private const string VarMentionUser = GlobalPrefix + "aiChatMentionUser";
    private const string VarStripMarkdown = GlobalPrefix + "aiChatStripMarkdown";
    private const string VarMaxChatMessages = GlobalPrefix + "aiChatMaxChatMessages";
    private const string VarTimeoutSeconds = GlobalPrefix + "aiChatTimeoutSeconds";
    private const string VarEnabled = GlobalPrefix + "aiChatEnabled";
    private const string VarAllowedRoles = GlobalPrefix + "aiChatAllowedRoles";
    private const string VarGlobalCooldownSeconds = GlobalPrefix + "aiChatGlobalCooldownSeconds";
    private const string VarUserCooldownSeconds = GlobalPrefix + "aiChatUserCooldownSeconds";
    private const string VarModBypassCooldown = GlobalPrefix + "aiChatModBypassCooldown";
    private const string VarMaxDailyRequests = GlobalPrefix + "aiChatMaxDailyRequests";
    private const string VarMaxPromptLength = GlobalPrefix + "aiChatMaxPromptLength";
    private const string VarCheckForUpdates = GlobalPrefix + "aiChatCheckForUpdates";
    private const string VarUpdateNotifyChat = GlobalPrefix + "aiChatUpdateNotifyChat";
    private const string VarUpdateChannel = GlobalPrefix + "aiChatUpdateChannel";

    // Global Variable Keys - Runtime & Cost Tracking
    private const string VarRuntimeEnabled = GlobalPrefix + "runtime_enabled";
    private const string VarLastGlobalIso = GlobalPrefix + "last_global_iso";
    private const string VarDailyDateUtc = GlobalPrefix + "daily_date_utc";
    private const string VarDailyRequests = GlobalPrefix + "daily_requests";
    private const string VarDailyInputTokens = GlobalPrefix + "daily_input_tokens";
    private const string VarDailyOutputTokens = GlobalPrefix + "daily_output_tokens";
    private const string VarTotalRequests = GlobalPrefix + "total_requests";
    private const string VarTotalInputTokens = GlobalPrefix + "total_input_tokens";
    private const string VarTotalOutputTokens = GlobalPrefix + "total_output_tokens";
    private const string VarMemoryChannel = GlobalPrefix + "memory_channel";
    private const string VarMemoryUserPrefix = GlobalPrefix + "memory_user_";
    private const string VarMemoryUserKeys = GlobalPrefix + "memory_user_keys";

    // Global Variable Keys - Update System
    private const string VarScriptVersion = GlobalPrefix + "script_version";
    private const string VarLatestVersion = GlobalPrefix + "latest_version";
    private const string VarUpdateAvailable = GlobalPrefix + "update_available";
    private const string VarLastUpdateCheckIso = GlobalPrefix + "last_update_check_iso";
    private const string VarLastManualUpdateIso = GlobalPrefix + "last_manual_update_iso";
    private const string VarLastDevCommitSha = GlobalPrefix + "last_dev_commit_sha";
    private const string VarLatestDevCommitSha = GlobalPrefix + "latest_dev_commit_sha";

    // Thread-Safety, Cooldown & Settings GUI State
    private static readonly object StateLock = new object();
    private static readonly object SettingsCacheLock = new object();
    private static readonly object SettingsGuiLock = new object();
    private static Window _activeSettingsWindow = null;
    private static DateTime _cachedSettingsMtimeUtc = DateTime.MinValue;
    private static string _cachedSettingsPath = null;
    private static bool _requestInFlight = false;
    private static readonly Dictionary<string, DateTime> UserCooldownMap = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    // Compiled Regexes with ReDoS Timeouts
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    private static readonly Regex StrictTagNameRegex = new Regex(
        @"^[vV]?\d+\.\d+(?:\.\d+){0,2}(?:-[0-9A-Za-z.-]+)?$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCleanVersionRegex = new Regex(
        @"^\d+\.\d+(?:\.\d+){0,2}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictCommitShaRegex = new Regex(
        @"^[0-9a-fA-F]{7,64}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex StrictUpdateFolderRegex = new Regex(
        @"^(?:\d+\.\d+(?:\.\d+){0,2}|dev-[0-9a-fA-F]{7,12})$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex SafeModelNameRegex = new Regex(
        @"^[A-Za-z0-9._:/-]{1,128}$",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex MarkdownLinkRegex = new Regex(
        @"\[([^\]]+)\]\((https?://[^\)]+)\)",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex MarkdownCodeBlockRegex = new Regex(
        @"```[A-Za-z0-9_-]*\s*",
        RegexOptions.Compiled,
        RegexTimeout);

    private static readonly Regex MultiWhitespaceRegex = new Regex(
        @"\s{2,}",
        RegexOptions.Compiled,
        RegexTimeout);

    // Internal Helper Classes
    private class AiConfig
    {
        public string Provider;
        public string Model;
        public string FallbackModel;
        public string ApiUrl;
        public bool AllowInsecureLocalHttp;
        public string SystemPrompt;
        public double Temperature;
        public int MaxOutputTokens;
        public int GeminiThinkingBudget;
        public string MemoryMode;
        public int MemoryTurns;
        public bool MentionUser;
        public bool StripMarkdown;
        public int MaxChatMessages;
        public int TimeoutSeconds;
        public bool ConfigEnabled;
        public string AllowedRoles;
        public int GlobalCooldownSeconds;
        public int UserCooldownSeconds;
        public bool ModBypassCooldown;
        public int MaxDailyRequests;
        public int MaxPromptLength;
    }

    private class ChatTurn
    {
        public string role;
        public string content;
    }

    protected class HttpPostResult
    {
        public int StatusCode;
        public string Body;
        public string ErrorMessage;
    }

    private class AiCallResult
    {
        public bool Success;
        public bool RateLimited;
        public bool ServiceUnavailable;
        public bool EmptyResponse;
        public string Text;
        public int InputTokens;
        public int OutputTokens;
        public string ErrorDetail;
    }

    // =========================================================================
    // ENTRY POINT 1: Main Command (!ai <prompt> / admin subcommands)
    // =========================================================================
    public bool Execute()
    {
        bool acquiredSlot = false;
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            AiConfig cfg = LoadConfig();

            string rawInput = GetArgString("rawInput");
            string userName = ResolveDisplayUserName();
            string userKey = ResolveUserCooldownKey(userName);
            LogDebug($"Execute: user='{userName}', rawInputLen={(rawInput != null ? rawInput.Length : 0)}, provider='{cfg.Provider}', model='{cfg.Model}'");

            // Empty input -> show usage
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                LogDebug("Execute aborted: empty rawInput -> sending usage.");
                SafeSendMessage(Msg("aiChatMsgUsage", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Check exact subcommands before treating input as an AI prompt
            if (TryHandleSubcommand(rawInput, lang, cfg, userName))
            {
                LogDebug($"Execute handled as subcommand: '{rawInput.Trim()}'");
                return true;
            }

            // Scheduled 24h update check (non-blocking relative to normal chat; max once per 24h)
            TryRunScheduledUpdateCheck(lang);

            // Kill-switch check
            if (!IsAiChatRuntimeEnabled(cfg.ConfigEnabled))
            {
                LogDebug("Execute blocked: AI chat runtime is disabled (kill-switch).");
                SafeSendMessage(Msg("aiChatMsgDisabled", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Defense-in-depth role check
            if (!HasAllowedRole(cfg.AllowedRoles))
            {
                LogDebug($"Execute blocked: user '{userName}' lacks required role '{cfg.AllowedRoles}'.");
                SafeSendMessage(Msg("aiChatMsgRoleDenied", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%role%", FormatRoleLabel(cfg.AllowedRoles)));
                return true;
            }

            // Prompt sanitization & length check
            string prompt = StripControlChars(rawInput).Trim();
            if (string.IsNullOrEmpty(prompt))
            {
                SafeSendMessage(Msg("aiChatMsgUsage", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (prompt.Length > cfg.MaxPromptLength)
            {
                SafeSendMessage(Msg("aiChatMsgPromptTooLong", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%max%", cfg.MaxPromptLength.ToString(CultureInfo.InvariantCulture)));
                return true;
            }

            bool isAdmin = HasAdminPermission(out _);
            bool bypassCooldown = isAdmin && cfg.ModBypassCooldown;
            DateTime nowUtc = GetUtcNow();

            int remainingGlobal = 0;
            int remainingUser = 0;
            bool dailyLimitHit = false;
            bool busy = false;
            List<ChatTurn> historySnapshot = null;

            lock (StateLock)
            {
                EnsureDailyCounterCurrentLocked(nowUtc);

                if (!bypassCooldown)
                {
                    remainingGlobal = GetRemainingGlobalCooldownLocked(nowUtc, cfg.GlobalCooldownSeconds);
                    if (remainingGlobal <= 0)
                        remainingUser = GetRemainingUserCooldownLocked(userKey, nowUtc, cfg.UserCooldownSeconds);
                }

                if (remainingGlobal <= 0 && remainingUser <= 0)
                {
                    if (cfg.MaxDailyRequests > 0)
                    {
                        int todayCount = GetGlobalInt(VarDailyRequests, 0);
                        if (todayCount >= cfg.MaxDailyRequests)
                            dailyLimitHit = true;
                    }

                    if (!dailyLimitHit)
                    {
                        if (_requestInFlight)
                        {
                            busy = true;
                        }
                        else
                        {
                            _requestInFlight = true;
                            acquiredSlot = true;
                            historySnapshot = LoadMemorySnapshotLocked(cfg.MemoryMode, userKey, cfg.MemoryTurns);
                        }
                    }
                }
            }

            if (remainingGlobal > 0)
            {
                LogDebug($"Execute blocked: global cooldown active ({remainingGlobal}s remaining).");
                SafeSendMessage(Msg("aiChatMsgGlobalCooldown", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%seconds%", remainingGlobal.ToString(CultureInfo.InvariantCulture)));
                return true;
            }

            if (remainingUser > 0)
            {
                LogDebug($"Execute blocked: user cooldown active for '{userName}' ({remainingUser}s remaining).");
                SafeSendMessage(Msg("aiChatMsgUserCooldown", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%seconds%", remainingUser.ToString(CultureInfo.InvariantCulture)));
                return true;
            }

            if (dailyLimitHit)
            {
                CPH.LogWarn($"{LogTag} Daily request cap reached ({cfg.MaxDailyRequests}). Request from '{SanitizeLogText(userName)}' blocked.");
                SafeSendMessage(Msg("aiChatMsgDailyLimitReached", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%limit%", cfg.MaxDailyRequests.ToString(CultureInfo.InvariantCulture)));
                return true;
            }

            if (busy)
            {
                LogDebug("Execute blocked: another AI request is currently in flight.");
                SafeSendMessage(Msg("aiChatMsgBusy", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Resolve API key (never persisted in GlobalVars, never logged)
            string apiKey = ResolveApiKey();
            bool keyRequired = IsApiKeyRequired(cfg.Provider);
            if (keyRequired && string.IsNullOrEmpty(apiKey))
            {
                CPH.LogError($"{LogTag} No API key found for provider '{cfg.Provider}'. Place your key in '{SanitizeLogText(GetApiKeyFilePath())}' or environment variable '{ApiKeyEnvVar}'.");
                SafeSendMessage(Msg("aiChatMsgMissingApiKey", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Resolve and validate endpoint URL
            if (!TryResolveEndpointUrl(cfg, out string endpointUrl, out string endpointError))
            {
                CPH.LogError($"{LogTag} Invalid AI endpoint configuration: {SanitizeLogText(endpointError)}");
                SafeSendMessage(Msg("aiChatMsgApiError", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Perform HTTP AI call OUTSIDE StateLock (resolve Streamer.bot variables in SystemPrompt per request)
            string resolvedSystemPrompt = ResolveSystemPromptVariables(cfg.SystemPrompt, userName);
            AiConfig requestCfg = CloneConfigWithSystemPrompt(cfg, resolvedSystemPrompt);
            if (IsDebugModeEnabled())
            {
                CPH.LogInfo($"{LogTag} [DEBUG] Provider={requestCfg.Provider}, Model={requestCfg.Model}, User={SanitizeLogText(userName)}");
                CPH.LogInfo($"{LogTag} [DEBUG] Sent SystemPrompt: {SanitizeLogText(RedactSecret(resolvedSystemPrompt ?? "", apiKey))}");
                CPH.LogInfo($"{LogTag} [DEBUG] Sent UserPrompt: {SanitizeLogText(RedactSecret(prompt ?? "", apiKey))}");
            }
            string effectiveModel = requestCfg.Model;
            AiCallResult result = InvokeAiProvider(requestCfg, endpointUrl, apiKey, userName, prompt, historySnapshot);

            // Automatic fallback model on transient overload (503/502/504/529) or rate-limit/quota (429)
            if (!result.Success &&
                (result.RateLimited || result.ServiceUnavailable) &&
                !string.IsNullOrWhiteSpace(cfg.FallbackModel) &&
                !string.Equals(cfg.FallbackModel, cfg.Model, StringComparison.OrdinalIgnoreCase))
            {
                AiConfig fallbackCfg = CloneConfigWithModel(requestCfg, cfg.FallbackModel);
                if (TryResolveEndpointUrl(fallbackCfg, out string fallbackUrl, out string fallbackUrlError))
                {
                    CPH.LogWarn($"{LogTag} Primary model '{cfg.Model}' unavailable/rate-limited ({SanitizeLogText(RedactSecret(result.ErrorDetail, apiKey))}); falling back to '{fallbackCfg.Model}'.");
                    effectiveModel = fallbackCfg.Model;
                    result = InvokeAiProvider(fallbackCfg, fallbackUrl, apiKey, userName, prompt, historySnapshot);
                }
                else
                {
                    CPH.LogWarn($"{LogTag} Fallback model '{cfg.FallbackModel}' skipped due to invalid endpoint: {SanitizeLogText(fallbackUrlError)}");
                }
            }

            if (!result.Success)
            {
                if (result.RateLimited)
                {
                    CPH.LogWarn($"{LogTag} AI provider '{cfg.Provider}' returned rate limit / quota error ({effectiveModel}): {SanitizeLogText(RedactSecret(result.ErrorDetail, apiKey))}");
                    SafeSendMessage(Msg("aiChatMsgRateLimited", lang).Replace("%user%", SanitizeUserName(userName)));
                }
                else if (result.EmptyResponse)
                {
                    CPH.LogWarn($"{LogTag} AI provider '{cfg.Provider}' ({effectiveModel}) returned an empty or filtered response.");
                    SafeSendMessage(Msg("aiChatMsgEmptyResponse", lang).Replace("%user%", SanitizeUserName(userName)));
                }
                else
                {
                    CPH.LogError($"{LogTag} AI call failed ({cfg.Provider}/{effectiveModel}): {SanitizeLogText(RedactSecret(result.ErrorDetail, apiKey))}");
                    SafeSendMessage(Msg("aiChatMsgApiError", lang).Replace("%user%", SanitizeUserName(userName)));
                }
                return true;
            }

            string cleanReply = FormatAiReply(result.Text, cfg.StripMarkdown);
            if (string.IsNullOrEmpty(cleanReply))
            {
                SafeSendMessage(Msg("aiChatMsgEmptyResponse", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Persist cooldowns, token/request stats, and conversation memory under StateLock
            lock (StateLock)
            {
                DateTime completedUtc = GetUtcNow();
                EnsureDailyCounterCurrentLocked(completedUtc);
                RecordCooldownsLocked(userKey, completedUtc);
                RecordUsageLocked(result.InputTokens, result.OutputTokens);
                AppendMemoryTurnLocked(cfg.MemoryMode, userKey, cfg.MemoryTurns, userName, prompt, cleanReply);
            }

            // Expose results as Streamer.bot arguments for optional follow-up Sub-Actions (TTS, Overlays, etc.)
            CPH.SetArgument("aiPrompt", prompt);
            CPH.SetArgument("aiResponse", cleanReply);
            CPH.SetArgument("aiProvider", cfg.Provider);
            CPH.SetArgument("aiModel", effectiveModel);
            CPH.SetArgument("aiInputTokens", result.InputTokens);
            CPH.SetArgument("aiOutputTokens", result.OutputTokens);

            // Send formatted response to chat (split safely if configured for up to 2 messages)
            LogDebug($"AI Reply ({effectiveModel}, history={(historySnapshot != null ? historySnapshot.Count : 0)} turns): {cleanReply}");
            SendAiReplyToChat(cleanReply, userName, cfg.MentionUser, cfg.MaxChatMessages);
            CPH.LogInfo($"{LogTag} Responded to '{SanitizeLogText(userName)}' via {cfg.Provider}/{effectiveModel} (in:{result.InputTokens}, out:{result.OutputTokens}).");
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in Execute: {SanitizeLogText(ex.Message)}");
        }
        finally
        {
            if (acquiredSlot)
            {
                lock (StateLock)
                {
                    _requestInFlight = false;
                }
            }
        }
        return true;
    }

    // =========================================================================
    // ENTRY POINT 2: Startup Update Check (optional: Streamer.bot Started)
    // =========================================================================
    public bool CheckForUpdate()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            bool defaultCheck = HasSettingsFile() ? LoadSettingsFromDiskCached().CheckForUpdates : true;
            if (!IsConfigBoolTrue("aiChatCheckForUpdates", VarCheckForUpdates, defaultCheck))
                return true;

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in CheckForUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // ENTRY POINT 3: Manual Update Check (!aiUpdate / !ai update)
    // =========================================================================
    public bool CheckUpdateManual()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);

            string rawInput = GetArgString("rawInput").ToLowerInvariant();
            string[] tokens = rawInput.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0 && (tokens[0] == "get" || tokens[0] == "getupdate" || tokens[0] == "download"))
            {
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport, out string channelOverride);
                HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
                return true;
            }

            if (!HasBroadcasterPermission(out string userName))
            {
                SafeSendMessage(Msg("aiChatMsgUpdateDenied", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (IsManualUpdateRateLimited())
            {
                CPH.LogInfo($"{LogTag} Manual update check throttled (cooldown active).");
                return true;
            }

            string manualChannel = "";
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] == "stable" || tokens[i] == "release" || tokens[i] == "main") manualChannel = "stable";
                else if (tokens[i] == "dev" || tokens[i] == "beta") manualChannel = "dev";
            }

            SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
            RunUpdateCheck(lang, isManualCommand: true, channelOverride: manualChannel);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in CheckUpdateManual: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // ENTRY POINT 4: 1-Click Update Downloader (!aiGetUpdate [force] [full] [stable|dev])
    // =========================================================================
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport, out string channelOverride);
            HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // ENTRY POINT 5: Native WPF Dark-Mode Settings GUI
    // =========================================================================
    public bool OpenSettingsGui()
    {
        try
        {
            EnsurePluginDirectoryAndReadmeLink();
            LoadSettingsFromDiskCached();

            lock (SettingsGuiLock)
            {
                if (_activeSettingsWindow != null)
                {
                    try
                    {
                        _activeSettingsWindow.Dispatcher.Invoke(new Action(() =>
                        {
                            if (_activeSettingsWindow != null)
                            {
                                if (_activeSettingsWindow.WindowState == WindowState.Minimized)
                                    _activeSettingsWindow.WindowState = WindowState.Normal;
                                _activeSettingsWindow.Activate();
                                _activeSettingsWindow.Topmost = true;
                                _activeSettingsWindow.Topmost = false;
                                _activeSettingsWindow.Focus();
                            }
                        }));
                        return true;
                    }
                    catch
                    {
                        _activeSettingsWindow = null;
                    }
                }
            }

            Thread staThread = new Thread(RunSettingsGuiThread);
            staThread.SetApartmentState(ApartmentState.STA);
            staThread.IsBackground = true;
            staThread.Start();
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error opening Settings GUI: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // SUBCOMMAND DISPATCHER (!ai help/on/off/reset/stats/resetlimit/update/getupdate)
    // =========================================================================
    private bool TryHandleSubcommand(string rawInput, string lang, AiConfig cfg, string userName)
    {
        string trimmed = rawInput.Trim();
        string[] tokens = trimmed.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return false;

        string first = tokens[0].ToLowerInvariant();

        // Single-word subcommands (avoid false positives on normal prompts like "!ai reset my PC")
        if (tokens.Length == 1)
        {
            if (first == "help" || first == "hilfe" || first == "?")
            {
                SafeSendMessage(Msg("aiChatMsgUsage", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            if (first == "on" || first == "enable" || first == "an")
            {
                if (!HasAdminPermission(out string adminUser))
                {
                    SafeSendMessage(Msg("aiChatMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(adminUser)));
                    return true;
                }
                SetVar(VarRuntimeEnabled, "true");
                CPH.LogInfo($"{LogTag} Enabled by '{SanitizeLogText(adminUser)}'.");
                SafeSendMessage(Msg("aiChatMsgEnabledSet", lang).Replace("%user%", SanitizeUserName(adminUser)));
                return true;
            }

            if (first == "off" || first == "disable" || first == "aus")
            {
                if (!HasAdminPermission(out string adminUser))
                {
                    SafeSendMessage(Msg("aiChatMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(adminUser)));
                    return true;
                }
                SetVar(VarRuntimeEnabled, "false");
                CPH.LogInfo($"{LogTag} Disabled by '{SanitizeLogText(adminUser)}'.");
                SafeSendMessage(Msg("aiChatMsgDisabledSet", lang).Replace("%user%", SanitizeUserName(adminUser)));
                return true;
            }

            if (first == "reset" || first == "clear" || first == "forget")
            {
                if (!HasAdminPermission(out string adminUser))
                {
                    SafeSendMessage(Msg("aiChatMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(adminUser)));
                    return true;
                }
                lock (StateLock)
                {
                    ClearAllMemoryLocked();
                }
                CPH.LogInfo($"{LogTag} Conversation memory cleared by '{SanitizeLogText(adminUser)}'.");
                SafeSendMessage(Msg("aiChatMsgMemoryCleared", lang).Replace("%user%", SanitizeUserName(adminUser)));
                return true;
            }

            if (first == "resetlimit")
            {
                if (!HasBroadcasterPermission(out string bcUser))
                {
                    SafeSendMessage(Msg("aiChatMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(bcUser)));
                    return true;
                }
                lock (StateLock)
                {
                    DateTime nowUtc = GetUtcNow();
                    SetVar(VarDailyDateUtc, nowUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                    SetVar(VarDailyRequests, "0");
                    SetVar(VarDailyInputTokens, "0");
                    SetVar(VarDailyOutputTokens, "0");
                }
                CPH.LogInfo($"{LogTag} Daily request counter reset by '{SanitizeLogText(bcUser)}'.");
                SafeSendMessage(Msg("aiChatMsgDailyLimitReset", lang).Replace("%user%", SanitizeUserName(bcUser)));
                return true;
            }

            if (first == "stats" || first == "status")
            {
                if (!HasAdminPermission(out string adminUser))
                {
                    SafeSendMessage(Msg("aiChatMsgPermissionDenied", lang).Replace("%user%", SanitizeUserName(adminUser)));
                    return true;
                }
                SendStatsMessage(lang, cfg);
                return true;
            }

            if (first == "version" || first == "update")
            {
                if (!HasBroadcasterPermission(out string bcUser))
                {
                    SafeSendMessage(Msg("aiChatMsgUpdateDenied", lang).Replace("%user%", SanitizeUserName(bcUser)));
                    return true;
                }
                if (IsManualUpdateRateLimited())
                {
                    CPH.LogInfo($"{LogTag} Manual update check throttled (cooldown active).");
                    return true;
                }
                SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
                RunUpdateCheck(lang, isManualCommand: true);
                return true;
            }

            if (first == "getupdate")
            {
                HandleGetUpdateCommand(lang, forceDownload: false, fullImport: false);
                return true;
            }

            return false;
        }

        // Multi-token update download subcommands: "!ai getupdate [force] [full] [stable|dev]"
        if (first == "getupdate" && AreAllUpdateFlags(tokens, 1))
        {
            ParseUpdateDownloadFlags(trimmed, out bool forceDownload, out bool fullImport, out string channelOverride);
            HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
            return true;
        }

        if (first == "update" && tokens.Length >= 2)
        {
            string second = tokens[1].ToLowerInvariant();
            if ((second == "get" || second == "getupdate" || second == "download") && AreAllUpdateFlags(tokens, 2))
            {
                ParseUpdateDownloadFlags(trimmed, out bool forceDownload, out bool fullImport, out string channelOverride);
                HandleGetUpdateCommand(lang, forceDownload, fullImport, channelOverride);
                return true;
            }
        }

        return false;
    }

    private bool AreAllUpdateFlags(string[] tokens, int startIndex)
    {
        for (int i = startIndex; i < tokens.Length; i++)
        {
            string p = tokens[i].ToLowerInvariant();
            if (p != "force" && p != "full" && p != "all" && p != "init" && p != "initial" && p != "stable" && p != "dev")
                return false;
        }
        return true;
    }

    private void SendStatsMessage(string lang, AiConfig cfg)
    {
        int dailyReq;
        int dailyIn;
        int dailyOut;
        int totalReq;
        lock (StateLock)
        {
            EnsureDailyCounterCurrentLocked(GetUtcNow());
            dailyReq = GetGlobalInt(VarDailyRequests, 0);
            dailyIn = GetGlobalInt(VarDailyInputTokens, 0);
            dailyOut = GetGlobalInt(VarDailyOutputTokens, 0);
            totalReq = GetGlobalInt(VarTotalRequests, 0);
        }

        string statusLabel = IsAiChatRuntimeEnabled(cfg.ConfigEnabled) ? "ON" : "OFF";
        string limitLabel = cfg.MaxDailyRequests > 0 ? cfg.MaxDailyRequests.ToString(CultureInfo.InvariantCulture) : "∞";
        int dailyTokens = dailyIn + dailyOut;

        string msg = Msg("aiChatMsgStats", lang)
            .Replace("%status%", statusLabel)
            .Replace("%provider%", cfg.Provider)
            .Replace("%model%", cfg.Model)
            .Replace("%dailyRequests%", dailyReq.ToString(CultureInfo.InvariantCulture))
            .Replace("%dailyLimit%", limitLabel)
            .Replace("%dailyTokens%", dailyTokens.ToString(CultureInfo.InvariantCulture))
            .Replace("%totalRequests%", totalReq.ToString(CultureInfo.InvariantCulture))
            .Replace("%version%", ScriptVersion);

        SafeSendMessage(msg);
    }

    // =========================================================================
    // AI PROVIDER DISPATCH & PAYLOAD BUILDERS
    // =========================================================================
    private AiCallResult InvokeAiProvider(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history)
    {
        int timeoutMs = cfg.TimeoutSeconds * 1000;

        if (cfg.Provider == "gemini")
            return CallGeminiNative(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs);

        if (cfg.Provider == "anthropic")
            return CallAnthropicMessages(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs);

        // OpenAI, OpenRouter, Groq, Ollama, Custom -> OpenAI Chat Completions format
        return CallOpenAiCompatible(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs);
    }

    private bool SupportsLegacyThinkingBudget(string model)
    {
        if (string.IsNullOrWhiteSpace(model)) return false;
        return model.Trim().StartsWith("gemini-2.5", StringComparison.OrdinalIgnoreCase);
    }

    private AiCallResult CallGeminiNative(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history,
        int timeoutMs)
    {
        // Gemini 3+ / 4+ deprecated thinkingBudget (sending thinkingBudget=0 causes HTTP 400 INVALID_ARGUMENT).
        // gemini-3.5-flash-lite defaults to MINIMAL thinking automatically when thinkingConfig is omitted.
        bool includeThinkingBudget = cfg.GeminiThinkingBudget >= 0 && SupportsLegacyThinkingBudget(cfg.Model);
        AiCallResult firstResult = ExecuteGeminiRequest(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs, includeThinkingBudget);

        // Resilience: If a Gemini model rejects thinkingConfig with HTTP 400 (even with a generic INVALID_ARGUMENT), retry once without thinkingConfig
        if (!firstResult.Success &&
            includeThinkingBudget &&
            firstResult.ErrorDetail != null &&
            firstResult.ErrorDetail.IndexOf("HTTP 400", StringComparison.Ordinal) >= 0)
        {
            CPH.LogWarn($"{LogTag} Model '{cfg.Model}' returned HTTP 400 with thinkingConfig; retrying once without thinkingConfig.");
            return ExecuteGeminiRequest(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs, false);
        }

        return firstResult;
    }

    private AiCallResult ExecuteGeminiRequest(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history,
        int timeoutMs,
        bool includeThinkingConfig)
    {
        var contents = new JArray();
        if (history != null)
        {
            for (int i = 0; i < history.Count; i++)
            {
                ChatTurn turn = history[i];
                if (turn == null || string.IsNullOrEmpty(turn.content)) continue;
                string geminiRole = string.Equals(turn.role, "assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                contents.Add(new JObject
                {
                    ["role"] = geminiRole,
                    ["parts"] = new JArray { new JObject { ["text"] = turn.content } }
                });
            }
        }

        string userContent = FormatPromptWithUserContext(cfg.MemoryMode, userName, prompt);
        contents.Add(new JObject
        {
            ["role"] = "user",
            ["parts"] = new JArray { new JObject { ["text"] = userContent } }
        });

        var generationConfig = new JObject
        {
            ["maxOutputTokens"] = cfg.MaxOutputTokens,
            ["temperature"] = cfg.Temperature
        };

        if (includeThinkingConfig)
        {
            generationConfig["thinkingConfig"] = new JObject
            {
                ["thinkingBudget"] = cfg.GeminiThinkingBudget
            };
        }

        var payload = new JObject
        {
            ["contents"] = contents,
            ["generationConfig"] = generationConfig
        };

        if (!string.IsNullOrWhiteSpace(cfg.SystemPrompt))
        {
            payload["systemInstruction"] = new JObject
            {
                ["parts"] = new JArray { new JObject { ["text"] = cfg.SystemPrompt } }
            };
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Official Gemini header authentication (safer than ?key= query parameter!)
        headers["x-goog-api-key"] = apiKey;

        HttpPostResult http = SendAiHttpPost(endpointUrl, payload.ToString(Formatting.None), headers, timeoutMs);
        if (http == null || http.StatusCode < 200 || http.StatusCode >= 300)
        {
            return BuildHttpErrorResult(http);
        }

        try
        {
            JObject root = JObject.Parse(http.Body);
            string extracted = ExtractGeminiText(root);
            int inTokens = ReadJsonInt(root, "usageMetadata", "promptTokenCount");
            int outTokens = ReadJsonInt(root, "usageMetadata", "candidatesTokenCount");
            int thoughtTokens = ReadJsonInt(root, "usageMetadata", "thoughtsTokenCount");
            if (thoughtTokens > 0) outTokens += thoughtTokens;

            if (string.IsNullOrWhiteSpace(extracted))
            {
                return new AiCallResult { Success = false, EmptyResponse = true, InputTokens = inTokens, OutputTokens = outTokens };
            }

            return new AiCallResult
            {
                Success = true,
                Text = extracted,
                InputTokens = inTokens,
                OutputTokens = outTokens
            };
        }
        catch (Exception ex)
        {
            return new AiCallResult { Success = false, ErrorDetail = "Invalid Gemini JSON: " + ex.Message };
        }
    }

    private string ExtractGeminiText(JObject root)
    {
        if (root == null) return "";
        JArray candidates = root["candidates"] as JArray;
        if (candidates == null || candidates.Count == 0) return "";
        JObject first = candidates[0] as JObject;
        if (first == null) return "";
        JObject content = first["content"] as JObject;
        if (content == null) return "";
        JArray parts = content["parts"] as JArray;
        if (parts == null || parts.Count == 0) return "";

        var sb = new StringBuilder();
        for (int i = 0; i < parts.Count; i++)
        {
            JObject part = parts[i] as JObject;
            if (part == null) continue;
            // Skip internal thought summaries if present
            if (part["thought"] != null && part["thought"].Type == JTokenType.Boolean && part["thought"].Value<bool>())
                continue;
            JToken textToken = part["text"];
            if (textToken != null && textToken.Type == JTokenType.String)
                sb.Append(textToken.ToString());
        }
        return sb.ToString().Trim();
    }

    private AiCallResult CallAnthropicMessages(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history,
        int timeoutMs)
    {
        var messages = new JArray();
        if (history != null)
        {
            for (int i = 0; i < history.Count; i++)
            {
                ChatTurn turn = history[i];
                if (turn == null || string.IsNullOrEmpty(turn.content)) continue;
                string role = string.Equals(turn.role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
                messages.Add(new JObject
                {
                    ["role"] = role,
                    ["content"] = turn.content
                });
            }
        }

        messages.Add(new JObject
        {
            ["role"] = "user",
            ["content"] = FormatPromptWithUserContext(cfg.MemoryMode, userName, prompt)
        });

        var payload = new JObject
        {
            ["model"] = cfg.Model,
            ["max_tokens"] = cfg.MaxOutputTokens,
            ["temperature"] = cfg.Temperature,
            ["messages"] = messages
        };

        if (!string.IsNullOrWhiteSpace(cfg.SystemPrompt))
            payload["system"] = cfg.SystemPrompt;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        headers["x-api-key"] = apiKey;
        headers["anthropic-version"] = "2023-06-01";

        HttpPostResult http = SendAiHttpPost(endpointUrl, payload.ToString(Formatting.None), headers, timeoutMs);
        if (http == null || http.StatusCode < 200 || http.StatusCode >= 300)
            return BuildHttpErrorResult(http);

        try
        {
            JObject root = JObject.Parse(http.Body);
            var sb = new StringBuilder();
            JArray contentArr = root["content"] as JArray;
            if (contentArr != null)
            {
                for (int i = 0; i < contentArr.Count; i++)
                {
                    JObject block = contentArr[i] as JObject;
                    if (block == null) continue;
                    string blockType = block["type"] != null ? block["type"].ToString() : "";
                    if (string.Equals(blockType, "text", StringComparison.OrdinalIgnoreCase) && block["text"] != null)
                        sb.Append(block["text"].ToString());
                }
            }

            int inTokens = ReadJsonInt(root, "usage", "input_tokens");
            int outTokens = ReadJsonInt(root, "usage", "output_tokens");
            string text = sb.ToString().Trim();

            if (string.IsNullOrWhiteSpace(text))
                return new AiCallResult { Success = false, EmptyResponse = true, InputTokens = inTokens, OutputTokens = outTokens };

            return new AiCallResult { Success = true, Text = text, InputTokens = inTokens, OutputTokens = outTokens };
        }
        catch (Exception ex)
        {
            return new AiCallResult { Success = false, ErrorDetail = "Invalid Anthropic JSON: " + ex.Message };
        }
    }

    private AiCallResult CallOpenAiCompatible(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history,
        int timeoutMs)
    {
        bool useMaxCompletionTokens = ShouldUseMaxCompletionTokens(cfg.Provider, cfg.Model);
        AiCallResult firstResult = ExecuteOpenAiCompatibleRequest(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs, useMaxCompletionTokens);

        // Auto-adapt if an OpenAI-compatible model requires max_completion_tokens instead of max_tokens
        if (!firstResult.Success &&
            !useMaxCompletionTokens &&
            firstResult.ErrorDetail != null &&
            firstResult.ErrorDetail.IndexOf("max_completion_tokens", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            CPH.LogInfo($"{LogTag} Retrying '{cfg.Model}' with max_completion_tokens.");
            return ExecuteOpenAiCompatibleRequest(cfg, endpointUrl, apiKey, userName, prompt, history, timeoutMs, true);
        }

        return firstResult;
    }

    private AiCallResult ExecuteOpenAiCompatibleRequest(
        AiConfig cfg,
        string endpointUrl,
        string apiKey,
        string userName,
        string prompt,
        List<ChatTurn> history,
        int timeoutMs,
        bool useMaxCompletionTokens)
    {
        var messages = new JArray();
        if (!string.IsNullOrWhiteSpace(cfg.SystemPrompt))
        {
            messages.Add(new JObject
            {
                ["role"] = "system",
                ["content"] = cfg.SystemPrompt
            });
        }

        if (history != null)
        {
            for (int i = 0; i < history.Count; i++)
            {
                ChatTurn turn = history[i];
                if (turn == null || string.IsNullOrEmpty(turn.content)) continue;
                string role = string.Equals(turn.role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
                messages.Add(new JObject
                {
                    ["role"] = role,
                    ["content"] = turn.content
                });
            }
        }

        messages.Add(new JObject
        {
            ["role"] = "user",
            ["content"] = FormatPromptWithUserContext(cfg.MemoryMode, userName, prompt)
        });

        var payload = new JObject
        {
            ["model"] = cfg.Model,
            ["messages"] = messages,
            ["temperature"] = cfg.Temperature
        };

        if (useMaxCompletionTokens)
            payload["max_completion_tokens"] = cfg.MaxOutputTokens;
        else
            payload["max_tokens"] = cfg.MaxOutputTokens;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(apiKey))
            headers["Authorization"] = "Bearer " + apiKey;

        if (cfg.Provider == "openrouter")
        {
            headers["HTTP-Referer"] = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
            headers["X-Title"] = "Streamer.bot AI Chat";
        }

        HttpPostResult http = SendAiHttpPost(endpointUrl, payload.ToString(Formatting.None), headers, timeoutMs);
        if (http == null || http.StatusCode < 200 || http.StatusCode >= 300)
            return BuildHttpErrorResult(http);

        try
        {
            JObject root = JObject.Parse(http.Body);
            string extracted = ExtractOpenAiText(root);
            int inTokens = ReadJsonInt(root, "usage", "prompt_tokens");
            int outTokens = ReadJsonInt(root, "usage", "completion_tokens");

            if (string.IsNullOrWhiteSpace(extracted))
                return new AiCallResult { Success = false, EmptyResponse = true, InputTokens = inTokens, OutputTokens = outTokens };

            return new AiCallResult { Success = true, Text = extracted, InputTokens = inTokens, OutputTokens = outTokens };
        }
        catch (Exception ex)
        {
            return new AiCallResult { Success = false, ErrorDetail = "Invalid OpenAI-compatible JSON: " + ex.Message };
        }
    }

    private bool ShouldUseMaxCompletionTokens(string provider, string model)
    {
        if (provider != "openai" || string.IsNullOrEmpty(model)) return false;
        string lower = model.Trim().ToLowerInvariant();
        return lower.StartsWith("o1", StringComparison.Ordinal) ||
               lower.StartsWith("o3", StringComparison.Ordinal) ||
               lower.StartsWith("o4", StringComparison.Ordinal) ||
               lower.StartsWith("gpt-5", StringComparison.Ordinal);
    }

    private string ExtractOpenAiText(JObject root)
    {
        if (root == null) return "";
        JArray choices = root["choices"] as JArray;
        if (choices == null || choices.Count == 0) return "";
        JObject first = choices[0] as JObject;
        if (first == null) return "";
        JObject message = first["message"] as JObject;
        if (message == null) return "";
        JToken content = message["content"];
        if (content == null) return "";
        if (content.Type == JTokenType.String)
            return content.ToString().Trim();

        if (content is JArray arr)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < arr.Count; i++)
            {
                JObject item = arr[i] as JObject;
                if (item != null && item["text"] != null)
                    sb.Append(item["text"].ToString());
            }
            return sb.ToString().Trim();
        }
        return "";
    }

    private AiCallResult BuildHttpErrorResult(HttpPostResult http)
    {
        if (http == null)
            return new AiCallResult { Success = false, ErrorDetail = "No HTTP response received." };

        string bodySnippet = !string.IsNullOrEmpty(http.Body) && http.Body.Length > 300
            ? http.Body.Substring(0, 300)
            : (http.Body ?? "");

        string detail = $"HTTP {http.StatusCode}: {http.ErrorMessage} {bodySnippet}".Trim();
        bool isRateLimit = http.StatusCode == 429 ||
                           (bodySnippet.IndexOf("RESOURCE_EXHAUSTED", StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (bodySnippet.IndexOf("rate_limit", StringComparison.OrdinalIgnoreCase) >= 0) ||
                           (bodySnippet.IndexOf("insufficient_quota", StringComparison.OrdinalIgnoreCase) >= 0);

        bool isServiceUnavailable = http.StatusCode == 503 || http.StatusCode == 502 || http.StatusCode == 504 || http.StatusCode == 529 ||
                                    (bodySnippet.IndexOf("UNAVAILABLE", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                    (bodySnippet.IndexOf("high demand", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                    (bodySnippet.IndexOf("overloaded", StringComparison.OrdinalIgnoreCase) >= 0);

        return new AiCallResult
        {
            Success = false,
            RateLimited = isRateLimit,
            ServiceUnavailable = isServiceUnavailable,
            ErrorDetail = detail
        };
    }

    private int ReadJsonInt(JObject root, string parentKey, string childKey)
    {
        try
        {
            JObject parent = root != null ? root[parentKey] as JObject : null;
            if (parent == null || parent[childKey] == null) return 0;
            int val;
            return int.TryParse(parent[childKey].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val) && val >= 0
                ? val
                : 0;
        }
        catch { return 0; }
    }

    // =========================================================================
    // ENDPOINT & API KEY RESOLUTION (SECURITY HARDENED)
    // =========================================================================
    private bool TryResolveEndpointUrl(AiConfig cfg, out string resolvedUrl, out string error)
    {
        resolvedUrl = "";
        error = null;

        if (string.IsNullOrWhiteSpace(cfg.Model) || !SafeModelNameRegex.IsMatch(cfg.Model))
        {
            error = "Model name contains invalid characters or is empty.";
            return false;
        }

        string url = cfg.ApiUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            switch (cfg.Provider)
            {
                case "gemini":
                    url = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(cfg.Model) + ":generateContent";
                    break;
                case "openai":
                    url = "https://api.openai.com/v1/chat/completions";
                    break;
                case "anthropic":
                    url = "https://api.anthropic.com/v1/messages";
                    break;
                case "openrouter":
                    url = "https://openrouter.ai/api/v1/chat/completions";
                    break;
                case "groq":
                    url = "https://api.groq.com/openai/v1/chat/completions";
                    break;
                case "ollama":
                    url = "http://127.0.0.1:11434/v1/chat/completions";
                    break;
                case "custom":
                    error = "Provider 'custom' requires aiChatApiUrl to be configured.";
                    return false;
                default:
                    error = "Unsupported provider: " + cfg.Provider;
                    return false;
            }
        }
        else if (cfg.Provider == "gemini" && url.IndexOf("{model}", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            url = url.Replace("{model}", Uri.EscapeDataString(cfg.Model));
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsed))
        {
            error = "Endpoint URL is not a valid absolute URI.";
            return false;
        }

        bool isHttps = string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        bool isHttp = string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

        if (!isHttps && !isHttp)
        {
            error = "Only HTTP(S) schemes are supported.";
            return false;
        }

        if (isHttp)
        {
            bool isLoopback = parsed.IsLoopback ||
                              string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(parsed.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);
            if (!isLoopback && !cfg.AllowInsecureLocalHttp)
            {
                error = "Plain HTTP is only allowed for localhost/127.0.0.1 unless aiChatAllowInsecureLocalHttp is true.";
                return false;
            }
        }

        resolvedUrl = parsed.AbsoluteUri;
        return true;
    }

    private bool IsApiKeyRequired(string provider)
    {
        return provider != "ollama" && provider != "custom";
    }

    private string ResolveApiKey()
    {
        EnsurePluginDirectoryAndReadmeLink();

        // Priority 1 (Recommended): Local file <Streamer.bot>\plugins\sbot_ai_chat\data\api_key.txt (never exported)
        string fileKey = ReadSecretFile(ApiKeyFileName);
        if (!string.IsNullOrEmpty(fileKey))
            return fileKey;

        // Priority 2 (Recommended): Environment variable SBOT_AI_CHAT_API_KEY
        string envKey = GetEnvironmentVariableValue(ApiKeyEnvVar);
        if (!string.IsNullOrEmpty(envKey))
            return envKey.Trim();

        // Priority 3 (Fallback only): Transient Action Argument aiChatApiKey (never saved to GlobalVar!)
        string argKey = GetArgString("aiChatApiKey");
        if (!string.IsNullOrEmpty(argKey))
            return argKey.Trim();

        return "";
    }

    private string ResolveGitHubToken()
    {
        // Optional private-repo support: NEVER read from Streamer.bot config args or GlobalVars!
        string fileToken = ReadSecretFile(GitHubTokenFileName);
        if (!string.IsNullOrEmpty(fileToken))
            return fileToken;

        string envToken = GetEnvironmentVariableValue(GitHubTokenEnvVar);
        if (!string.IsNullOrEmpty(envToken))
            return envToken.Trim();

        return "";
    }

    private const string DpapiSecretPrefix = "dpapi:";

    private static bool ResolveProtectedDataTypes(out Type pdType, out Type scopeType)
    {
        pdType = Type.GetType("System.Security.Cryptography.ProtectedData, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.ProtectedData, System.Security", false);
        scopeType = Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security.Cryptography.ProtectedData", false)
            ?? Type.GetType("System.Security.Cryptography.DataProtectionScope, System.Security", false);
        if (pdType == null || scopeType == null)
        {
            try
            {
                System.Reflection.Assembly asm = System.Reflection.Assembly.Load("System.Security, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a");
                if (asm != null)
                {
                    pdType = asm.GetType("System.Security.Cryptography.ProtectedData", false);
                    scopeType = asm.GetType("System.Security.Cryptography.DataProtectionScope", false);
                }
            }
            catch { }
        }
        return pdType != null && scopeType != null;
    }

    private static bool TryProtectSecretDpapi(string plainText, out string protectedText)
    {
        protectedText = null;
        try
        {
            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Protect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] plainBytes = new UTF8Encoding(false).GetBytes(plainText);
            byte[] cipherBytes = (byte[])method.Invoke(null, new object[] { plainBytes, null, currentUserScope });
            if (cipherBytes == null || cipherBytes.Length == 0)
                return false;

            protectedText = DpapiSecretPrefix + Convert.ToBase64String(cipherBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryUnprotectSecretDpapi(string storedText, out string plainText)
    {
        plainText = null;
        try
        {
            if (string.IsNullOrEmpty(storedText) || !storedText.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                return false;

            if (!ResolveProtectedDataTypes(out Type pdType, out Type scopeType))
                return false;

            object currentUserScope = Enum.Parse(scopeType, "CurrentUser");
            var method = pdType.GetMethod("Unprotect", new Type[] { typeof(byte[]), typeof(byte[]), scopeType });
            if (method == null)
                return false;

            byte[] cipherBytes = Convert.FromBase64String(storedText.Substring(DpapiSecretPrefix.Length).Trim());
            byte[] plainBytes = (byte[])method.Invoke(null, new object[] { cipherBytes, null, currentUserScope });
            if (plainBytes == null)
                return false;

            plainText = new UTF8Encoding(false).GetString(plainBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    protected string ReadSecretFile(string fileName)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return "";
            string path = Path.Combine(GetDataDirectory(), safeName);
            if (!File.Exists(path)) return "";
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            string raw = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = StripControlChars(lines[i] ?? "").Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                raw = line;
                break;
            }
            if (string.IsNullOrEmpty(raw)) return "";
            if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                return TryUnprotectSecretDpapi(raw, out string decrypted)
                    ? StripControlChars(decrypted).Trim()
                    : "";
            }
            // Auto-migrate legacy plaintext secret file to Windows DPAPI (best-effort)
            try { SaveSecretFile(safeName, raw); } catch { }
            return raw;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not read local secret file: {SanitizeLogText(ex.Message)}");
            return "";
        }
    }

    protected bool SaveSecretFile(string fileName, string secretValue)
    {
        try
        {
            string safeName = Path.GetFileName(fileName ?? "");
            if (string.IsNullOrEmpty(safeName)) return false;
            string dataDir = GetDataDirectory();
            Directory.CreateDirectory(dataDir);
            string path = Path.Combine(dataDir, safeName);
            string cleaned = StripControlChars(secretValue ?? "").Trim();
            if (string.IsNullOrEmpty(cleaned))
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            if (!TryProtectSecretDpapi(cleaned, out string toWrite) || string.IsNullOrEmpty(toWrite) || !toWrite.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
            {
                CPH.LogWarn($"{LogTag} DPAPI nicht verfügbar - Secret wurde NICHT gespeichert (kein Klartext-Fallback).");
                return false;
            }
            string tmpPath = path + ".tmp";
            File.WriteAllText(tmpPath, toWrite, new UTF8Encoding(false));
            if (File.Exists(path))
                File.Replace(tmpPath, path, null);
            else
                File.Move(tmpPath, path);
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Failed to save secret file: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    private string RedactSecret(string text, string secret)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (string.IsNullOrEmpty(secret)) return text;
        return text.Replace(secret, "[REDACTED]");
    }

    // =========================================================================
    // CONFIG & RUNTIME HELPERS
    // =========================================================================
    private AiConfig LoadConfig()
    {
        AiPluginSettings js = LoadSettingsFromDiskCached();

        string provider = NormalizeProvider(GetConfigString("aiChatProvider", VarProvider, js != null && !string.IsNullOrWhiteSpace(js.Provider) ? js.Provider : DefaultProvider));
        string model = GetConfigString("aiChatModel", VarModel, js != null && !string.IsNullOrWhiteSpace(js.Model) ? js.Model : "");
        if (string.IsNullOrWhiteSpace(model))
            model = GetDefaultModelForProvider(provider);

        double temp = GetConfigDouble("aiChatTemperature", VarTemperature, js != null ? js.Temperature : 0.7, 0.0, 2.0);
        int maxTokens = GetConfigInt("aiChatMaxOutputTokens", VarMaxOutputTokens, js != null ? js.MaxOutputTokens : 250, 16, MaxOutputTokensHardCap);
        int thinkingBudget = GetConfigInt("aiChatGeminiThinkingBudget", VarGeminiThinkingBudget, js != null ? js.GeminiThinkingBudget : -1, -1, 24576);
        string memoryMode = NormalizeMemoryMode(GetConfigString("aiChatMemoryMode", VarMemoryMode, js != null && !string.IsNullOrWhiteSpace(js.MemoryMode) ? js.MemoryMode : "channel"));
        int memoryTurns = GetConfigInt("aiChatMemoryTurns", VarMemoryTurns, js != null ? js.MemoryTurns : 4, 0, MaxMemoryTurnsHardCap);
        int maxChatMessages = GetConfigInt("aiChatMaxChatMessages", VarMaxChatMessages, js != null ? js.MaxChatMessages : 1, 1, MaxChatMessagesHardCap);
        int timeoutSeconds = GetConfigInt("aiChatTimeoutSeconds", VarTimeoutSeconds, js != null ? js.TimeoutSeconds : 20, 5, 60);
        int globalCd = GetConfigInt("aiChatGlobalCooldownSeconds", VarGlobalCooldownSeconds, js != null ? js.GlobalCooldownSeconds : 10, 0, 3600);
        int userCd = GetConfigInt("aiChatUserCooldownSeconds", VarUserCooldownSeconds, js != null ? js.UserCooldownSeconds : 30, 0, 3600);
        int maxDaily = GetConfigInt("aiChatMaxDailyRequests", VarMaxDailyRequests, js != null ? js.MaxDailyRequests : 100, 0, 100000);
        int maxPrompt = GetConfigInt("aiChatMaxPromptLength", VarMaxPromptLength, js != null ? js.MaxPromptLength : 300, 20, MaxPromptLengthHardCap);

        return new AiConfig
        {
            Provider = provider,
            Model = model.Trim(),
            FallbackModel = GetConfigString("aiChatFallbackModel", VarFallbackModel, js != null && js.FallbackModel != null ? js.FallbackModel : "").Trim(),
            ApiUrl = GetConfigString("aiChatApiUrl", VarApiUrl, js != null && js.ApiUrl != null ? js.ApiUrl : "").Trim(),
            AllowInsecureLocalHttp = IsConfigBoolTrue("aiChatAllowInsecureLocalHttp", VarAllowInsecureLocalHttp, js != null ? js.AllowInsecureLocalHttp : false),
            SystemPrompt = GetConfigString("aiChatSystemPrompt", VarSystemPrompt, js != null && !string.IsNullOrWhiteSpace(js.SystemPrompt) ? js.SystemPrompt : DefaultSystemPrompt),
            Temperature = temp,
            MaxOutputTokens = maxTokens,
            GeminiThinkingBudget = thinkingBudget,
            MemoryMode = memoryMode,
            MemoryTurns = memoryTurns,
            MentionUser = IsConfigBoolTrue("aiChatMentionUser", VarMentionUser, js != null ? js.MentionUser : true),
            StripMarkdown = IsConfigBoolTrue("aiChatStripMarkdown", VarStripMarkdown, js != null ? js.StripMarkdown : true),
            MaxChatMessages = maxChatMessages,
            TimeoutSeconds = timeoutSeconds,
            ConfigEnabled = IsConfigBoolTrue("aiChatEnabled", VarEnabled, js != null ? js.Enabled : true),
            AllowedRoles = NormalizeAllowedRoles(GetConfigString("aiChatAllowedRoles", VarAllowedRoles, js != null && !string.IsNullOrWhiteSpace(js.AllowedRoles) ? js.AllowedRoles : "everyone")),
            GlobalCooldownSeconds = globalCd,
            UserCooldownSeconds = userCd,
            ModBypassCooldown = IsConfigBoolTrue("aiChatModBypassCooldown", VarModBypassCooldown, js != null ? js.ModBypassCooldown : true),
            MaxDailyRequests = maxDaily,
            MaxPromptLength = maxPrompt
        };
    }

    private AiConfig CloneConfigWithModel(AiConfig source, string overrideModel)
    {
        return new AiConfig
        {
            Provider = source.Provider,
            Model = overrideModel != null ? overrideModel.Trim() : source.Model,
            FallbackModel = "",
            ApiUrl = source.ApiUrl,
            AllowInsecureLocalHttp = source.AllowInsecureLocalHttp,
            SystemPrompt = source.SystemPrompt,
            Temperature = source.Temperature,
            MaxOutputTokens = source.MaxOutputTokens,
            GeminiThinkingBudget = source.GeminiThinkingBudget,
            MemoryMode = source.MemoryMode,
            MemoryTurns = source.MemoryTurns,
            MentionUser = source.MentionUser,
            StripMarkdown = source.StripMarkdown,
            MaxChatMessages = source.MaxChatMessages,
            TimeoutSeconds = source.TimeoutSeconds,
            ConfigEnabled = source.ConfigEnabled,
            AllowedRoles = source.AllowedRoles,
            GlobalCooldownSeconds = source.GlobalCooldownSeconds,
            UserCooldownSeconds = source.UserCooldownSeconds,
            ModBypassCooldown = source.ModBypassCooldown,
            MaxDailyRequests = source.MaxDailyRequests,
            MaxPromptLength = source.MaxPromptLength
        };
    }

    private AiConfig CloneConfigWithSystemPrompt(AiConfig source, string resolvedSystemPrompt)
    {
        return new AiConfig
        {
            Provider = source.Provider,
            Model = source.Model,
            FallbackModel = source.FallbackModel,
            ApiUrl = source.ApiUrl,
            AllowInsecureLocalHttp = source.AllowInsecureLocalHttp,
            SystemPrompt = resolvedSystemPrompt,
            Temperature = source.Temperature,
            MaxOutputTokens = source.MaxOutputTokens,
            GeminiThinkingBudget = source.GeminiThinkingBudget,
            MemoryMode = source.MemoryMode,
            MemoryTurns = source.MemoryTurns,
            MentionUser = source.MentionUser,
            StripMarkdown = source.StripMarkdown,
            MaxChatMessages = source.MaxChatMessages,
            TimeoutSeconds = source.TimeoutSeconds,
            ConfigEnabled = source.ConfigEnabled,
            AllowedRoles = source.AllowedRoles,
            GlobalCooldownSeconds = source.GlobalCooldownSeconds,
            UserCooldownSeconds = source.UserCooldownSeconds,
            ModBypassCooldown = source.ModBypassCooldown,
            MaxDailyRequests = source.MaxDailyRequests,
            MaxPromptLength = source.MaxPromptLength
        };
    }

    private const int MaxResolvedVarLength = 500;
    private static readonly Regex PromptUserVarRegex = new Regex(@"(?:%|~)user:([A-Za-z0-9_.\-]+)(?:%|~)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PromptGlobalVarRegex = new Regex(@"~([A-Za-z0-9_.\-]+)~", RegexOptions.Compiled);
    private static readonly Regex PromptArgVarRegex = new Regex(@"%([A-Za-z0-9_.\-]+)%", RegexOptions.Compiled);

    protected sealed class PromptVarEntry
    {
        public string Name;
        public string InsertToken;
        public string Source;
        public string Description;
        public string Preview;
        public string DisplayText;
    }

    protected static bool IsSensitiveVariableName(string varName)
    {
        if (string.IsNullOrWhiteSpace(varName)) return false;
        string lower = varName.Trim().ToLowerInvariant();
        return lower.Contains("apikey") ||
               lower.Contains("api_key") ||
               lower.Contains("secret") ||
               lower.Contains("token") ||
               lower.Contains("password") ||
               lower.Contains("passwd") ||
               lower.Contains("bearer") ||
               lower.Contains("cookie") ||
               lower.Contains("auth");
    }

    private string SanitizeResolvedVarValue(object raw)
    {
        if (raw == null) return null;
        string text = raw is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture)
            : raw.ToString();
        if (text == null) return null;
        text = StripControlChars(text).Trim();
        if (text.Length > MaxResolvedVarLength)
            text = text.Substring(0, MaxResolvedVarLength) + "...";
        return text;
    }

    private bool TryResolveGlobalVarValue(string varName, out string resolved)
    {
        resolved = null;
        if (string.IsNullOrWhiteSpace(varName) || IsSensitiveVariableName(varName)) return false;
        try
        {
            object pVal = CPH.GetGlobalVar<object>(varName, true);
            if (pVal != null)
            {
                resolved = SanitizeResolvedVarValue(pVal);
                return resolved != null;
            }
        }
        catch { }

        try
        {
            object tVal = CPH.GetGlobalVar<object>(varName, false);
            if (tVal != null)
            {
                resolved = SanitizeResolvedVarValue(tVal);
                return resolved != null;
            }
        }
        catch { }

        return false;
    }

    private bool IsDebugModeEnabled()
    {
        try
        {
            AiPluginSettings js = LoadSettingsFromDiskCached();
            return js != null && js.DebugMode;
        }
        catch { return false; }
    }

    private void LogDebug(string message)
    {
        if (string.IsNullOrEmpty(message) || !IsDebugModeEnabled()) return;
        try { CPH.LogInfo($"{LogTag} [DEBUG] {SanitizeLogText(message)}"); } catch { }
    }

    private sealed class BroadcasterChannelSnapshot
    {
        public bool Loaded;
        public string BroadcasterName;
        public string Game;
        public string Title;
    }

    private void EnsureBroadcasterSnapshot(BroadcasterChannelSnapshot snap)
    {
        if (snap == null || snap.Loaded) return;
        snap.Loaded = true;
        try
        {
            var bc = CPH.TwitchGetBroadcaster();
            if (bc == null) return;

            var bcType = bc.GetType();
            var bcNameProp = bcType.GetProperty("UserName") ?? bcType.GetProperty("UserLogin");
            var bcNameField = bcType.GetField("UserName") ?? bcType.GetField("UserLogin");
            string bcName = bcNameProp != null ? bcNameProp.GetValue(bc, null) as string : (bcNameField != null ? bcNameField.GetValue(bc) as string : null);
            if (!string.IsNullOrWhiteSpace(bcName)) snap.BroadcasterName = bcName;

            var bcIdProp = bcType.GetProperty("UserId");
            var bcIdField = bcType.GetField("UserId");
            string bcId = bcIdProp != null ? bcIdProp.GetValue(bc, null) as string : (bcIdField != null ? bcIdField.GetValue(bc) as string : null);
            if (string.IsNullOrWhiteSpace(bcId)) return;

            var extMethod = CPH.GetType().GetMethod("TwitchGetExtendedUserInfoById", new[] { typeof(string) });
            if (extMethod == null) return;
            object ext = extMethod.Invoke(CPH, new object[] { bcId });
            if (ext == null) return;

            var extType = ext.GetType();
            Func<string, string> readStr = propName =>
            {
                var p = extType.GetProperty(propName);
                if (p != null) return p.GetValue(ext, null) as string;
                var f = extType.GetField(propName);
                if (f != null) return f.GetValue(ext) as string;
                return null;
            };

            string game = readStr("Game");
            if (!string.IsNullOrWhiteSpace(game)) snap.Game = game;

            string title = readStr("ChannelTitle") ?? readStr("Title");
            if (!string.IsNullOrWhiteSpace(title)) snap.Title = title;

            if (string.IsNullOrWhiteSpace(snap.BroadcasterName))
            {
                string extName = readStr("UserName") ?? readStr("UserLogin");
                if (!string.IsNullOrWhiteSpace(extName)) snap.BroadcasterName = extName;
            }
        }
        catch { }
    }

    private object InvokeGenericUserVarMethod(string methodName, string userKey, string varName, bool persisted)
    {
        if (string.IsNullOrWhiteSpace(userKey) || string.IsNullOrWhiteSpace(varName)) return null;
        try
        {
            var methods = CPH.GetType().GetMethods();
            for (int i = 0; i < methods.Length; i++)
            {
                var m = methods[i];
                if (m.Name != methodName || !m.IsGenericMethodDefinition) continue;
                var pars = m.GetParameters();
                if (pars.Length == 3 &&
                    pars[0].ParameterType == typeof(string) &&
                    pars[1].ParameterType == typeof(string) &&
                    pars[2].ParameterType == typeof(bool))
                {
                    var closed = m.MakeGenericMethod(typeof(object));
                    return closed.Invoke(CPH, new object[] { userKey, varName, persisted });
                }
            }
        }
        catch { }
        return null;
    }

    private bool TryResolveUserVarValue(string varName, string userName, out string resolved)
    {
        resolved = null;
        if (string.IsNullOrWhiteSpace(varName) || IsSensitiveVariableName(varName)) return false;

        string userId = GetArgString("userId");
        string userLogin = GetArgString("userName");
        if (string.IsNullOrWhiteSpace(userLogin)) userLogin = userName;

        bool[] persistedOrder = new bool[] { true, false };
        for (int p = 0; p < persistedOrder.Length; p++)
        {
            bool persisted = persistedOrder[p];
            object val = null;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                val = InvokeGenericUserVarMethod("GetTwitchUserVarById", userId, varName, persisted);
                if (val == null) val = InvokeGenericUserVarMethod("GetYouTubeUserVarById", userId, varName, persisted);
            }
            if (val == null && !string.IsNullOrWhiteSpace(userLogin))
            {
                val = InvokeGenericUserVarMethod("GetTwitchUserVar", userLogin, varName, persisted);
                if (val == null) val = InvokeGenericUserVarMethod("GetYouTubeUserVar", userLogin, varName, persisted);
                if (val == null) val = InvokeGenericUserVarMethod("GetUserVar", userLogin, varName, persisted);
            }
            if (val != null)
            {
                resolved = SanitizeResolvedVarValue(val);
                if (resolved != null) return true;
            }
        }
        return false;
    }

    private bool TryResolveArgOrFallbackValue(string varName, string userName, BroadcasterChannelSnapshot bcSnap, out string resolved)
    {
        resolved = null;
        if (string.IsNullOrWhiteSpace(varName) || IsSensitiveVariableName(varName)) return false;

        try
        {
            if (CPH.TryGetArg<object>(varName, out object argVal) && argVal != null)
            {
                resolved = SanitizeResolvedVarValue(argVal);
                return resolved != null;
            }
        }
        catch { }

        // Built-in fallbacks
        string lower = varName.ToLowerInvariant();
        if (lower == "user" || lower == "username")
        {
            if (!string.IsNullOrWhiteSpace(userName))
            {
                resolved = SanitizeResolvedVarValue(userName);
                return resolved != null;
            }
        }
        else if (lower == "game" || lower == "gamename" || lower == "category")
        {
            EnsureBroadcasterSnapshot(bcSnap);
            if (!string.IsNullOrWhiteSpace(bcSnap.Game))
            {
                resolved = SanitizeResolvedVarValue(bcSnap.Game);
                return resolved != null;
            }
        }
        else if (lower == "title" || lower == "streamtitle" || lower == "channeltitle")
        {
            EnsureBroadcasterSnapshot(bcSnap);
            if (!string.IsNullOrWhiteSpace(bcSnap.Title))
            {
                resolved = SanitizeResolvedVarValue(bcSnap.Title);
                return resolved != null;
            }
        }
        else if (lower == "broadcaster" || lower == "broadcastuser" || lower == "broadcastusername")
        {
            EnsureBroadcasterSnapshot(bcSnap);
            if (!string.IsNullOrWhiteSpace(bcSnap.BroadcasterName))
            {
                resolved = SanitizeResolvedVarValue(bcSnap.BroadcasterName);
                return resolved != null;
            }
        }
        else if (lower == "date")
        {
            resolved = GetUtcNow().ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return true;
        }
        else if (lower == "time")
        {
            resolved = GetUtcNow().ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            return true;
        }

        // Fallback to Global Variables (persisted, then temporary), then User Variables
        if (TryResolveGlobalVarValue(varName, out resolved))
            return true;
        return TryResolveUserVarValue(varName, userName, out resolved);
    }

    protected string ResolveSystemPromptVariables(string systemPrompt, string userName)
    {
        if (string.IsNullOrEmpty(systemPrompt)) return systemPrompt;

        var bcSnap = new BroadcasterChannelSnapshot();

        string result = PromptUserVarRegex.Replace(systemPrompt, match =>
        {
            string varName = match.Groups[1].Value;
            if (TryResolveUserVarValue(varName, userName, out string val))
                return val;
            return match.Value;
        });

        result = PromptGlobalVarRegex.Replace(result, match =>
        {
            string varName = match.Groups[1].Value;
            if (TryResolveGlobalVarValue(varName, out string val))
                return val;
            return match.Value;
        });

        result = PromptArgVarRegex.Replace(result, match =>
        {
            string varName = match.Groups[1].Value;
            if (TryResolveArgOrFallbackValue(varName, userName, bcSnap, out string val))
                return val;
            return match.Value;
        });

        return result;
    }

    protected List<PromptVarEntry> CollectAvailablePromptVariables()
    {
        var entries = new List<PromptVarEntry>();
        var seenTokens = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        Action<string, string, string, string, string> addEntry = (name, token, source, desc, preview) =>
        {
            if (string.IsNullOrWhiteSpace(name) || IsSensitiveVariableName(name)) return;
            if (seenTokens.ContainsKey(token)) return;
            seenTokens[token] = true;
            string shortPreview = "";
            if (!string.IsNullOrWhiteSpace(preview))
            {
                string clean = StripControlChars(preview).Trim();
                shortPreview = clean.Length > 40 ? clean.Substring(0, 40) + "..." : clean;
            }
            string detail = !string.IsNullOrWhiteSpace(shortPreview)
                ? ("= " + shortPreview)
                : (!string.IsNullOrWhiteSpace(desc) ? desc : "");
            string display = "[" + source + "] " + token + (string.IsNullOrEmpty(detail) ? "" : ("  —  " + detail));
            entries.Add(new PromptVarEntry
            {
                Name = name,
                InsertToken = token,
                Source = source,
                Description = desc ?? "",
                Preview = shortPreview,
                DisplayText = display
            });
        };

        // 1. Standard Streamer.bot Action Arguments
        var builtInArgs = new[]
        {
            new[] { "user", "Anzeigename des Fragestellers" },
            new[] { "userName", "Benutzername (Login) des Fragestellers" },
            new[] { "userId", "Plattform-ID des Fragestellers" },
            new[] { "broadcaster", "Name des Streamers / Kanals" },
            new[] { "game", "Aktuelles Spiel / Kategorie" },
            new[] { "title", "Aktueller Stream-Titel" },
            new[] { "isSubscribed", "Ist der Nutzer Subscriber (True/False)" },
            new[] { "isModerator", "Ist der Nutzer Moderator (True/False)" },
            new[] { "isVip", "Ist der Nutzer VIP (True/False)" },
            new[] { "command", "Ausgelöster Chat-Befehl (z. B. !ai)" },
            new[] { "rawInput", "Nachricht / Frage des Nutzers" },
            new[] { "date", "Aktuelles Datum (YYYY-MM-DD)" },
            new[] { "time", "Aktuelle Uhrzeit (HH:mm)" }
        };
        for (int i = 0; i < builtInArgs.Length; i++)
        {
            string argName = builtInArgs[i][0];
            addEntry(argName, "%" + argName + "%", "Arg", builtInArgs[i][1], "");
        }

        // 2. Live Streamer.bot Global Variables (persisted + temporary)
        Action<bool, string> loadGlobals = (persisted, badge) =>
        {
            try
            {
                var method = CPH.GetType().GetMethod("GetGlobalVarValues", new[] { typeof(bool) });
                if (method == null) return;
                var rawList = method.Invoke(CPH, new object[] { persisted }) as System.Collections.IEnumerable;
                if (rawList == null) return;

                var names = new List<KeyValuePair<string, string>>();
                foreach (object item in rawList)
                {
                    if (item == null) continue;
                    var itemType = item.GetType();
                    var nameProp = itemType.GetProperty("VariableName") ?? itemType.GetProperty("Name");
                    if (nameProp == null) continue;
                    string varName = nameProp.GetValue(item, null) as string;
                    if (string.IsNullOrWhiteSpace(varName) || IsSensitiveVariableName(varName)) continue;

                    string preview = "";
                    var valProp = itemType.GetProperty("Value");
                    object valObj = valProp != null ? valProp.GetValue(item, null) : null;
                    if (valObj == null)
                    {
                        try { valObj = CPH.GetGlobalVar<object>(varName, persisted); } catch { }
                    }
                    if (valObj != null) preview = valObj.ToString();
                    names.Add(new KeyValuePair<string, string>(varName, preview));
                }

                names.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
                for (int i = 0; i < names.Count; i++)
                {
                    addEntry(names[i].Key, "~" + names[i].Key + "~", badge, "", names[i].Value);
                }
            }
            catch { }
        };

        loadGlobals(true, "Global");
        loadGlobals(false, "Temp");

        // 3. Streamer.bot User Variables (live discovery if supported + common user vars)
        Action<string, bool, string> loadUserVarNames = (methodName, persisted, badge) =>
        {
            try
            {
                var method = CPH.GetType().GetMethod(methodName, new[] { typeof(bool) });
                if (method == null) return;
                var rawList = method.Invoke(CPH, new object[] { persisted }) as System.Collections.IEnumerable;
                if (rawList == null) return;

                var names = new List<string>();
                foreach (object item in rawList)
                {
                    if (item == null) continue;
                    var itemType = item.GetType();
                    var nameProp = itemType.GetProperty("VariableName") ?? itemType.GetProperty("Name");
                    string varName = nameProp != null ? nameProp.GetValue(item, null) as string : item as string;
                    if (string.IsNullOrWhiteSpace(varName) || IsSensitiveVariableName(varName)) continue;
                    names.Add(varName);
                }
                names.Sort(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < names.Count; i++)
                    addEntry(names[i], "%user:" + names[i] + "%", badge, "User-Variable des Chatters", "");
            }
            catch { }
        };
        loadUserVarNames("GetTwitchUserVarValues", true, "User");
        loadUserVarNames("GetTwitchUserVarValues", false, "UserTemp");
        loadUserVarNames("GetUserVarValues", true, "User");
        loadUserVarNames("GetUserVarValues", false, "UserTemp");

        var commonUserVars = new[]
        {
            new[] { "points", "Punkte / Währung des Chatters" },
            new[] { "rupees", "Rubine / Kanalwährung des Chatters" },
            new[] { "coins", "Coins / Währung des Chatters" },
            new[] { "watchtime", "Watchtime des Chatters" },
            new[] { "messages", "Anzahl Chat-Nachrichten des Chatters" },
            new[] { "rank", "Aktueller Rang des Chatters" },
            new[] { "level", "Aktuelles Level des Chatters" },
            new[] { "xp", "Erfahrungspunkte des Chatters" },
            new[] { "wins", "Gewinne des Chatters" },
            new[] { "deaths", "Tode / Counter des Chatters" },
            new[] { "streak", "Aktuelle Streak des Chatters" }
        };
        for (int i = 0; i < commonUserVars.Length; i++)
        {
            string uName = commonUserVars[i][0];
            addEntry(uName, "%user:" + uName + "%", "User", commonUserVars[i][1], "");
        }

        return entries;
    }

    private string NormalizeProvider(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DefaultProvider;
        string s = raw.Trim().ToLowerInvariant();
        switch (s)
        {
            case "gemini":
            case "google":
            case "google-gemini":
            case "aistudio":
                return "gemini";
            case "openai":
            case "gpt":
            case "chatgpt":
                return "openai";
            case "anthropic":
            case "claude":
                return "anthropic";
            case "openrouter":
                return "openrouter";
            case "groq":
                return "groq";
            case "ollama":
            case "local":
                return "ollama";
            case "custom":
            case "openai-compatible":
            case "lmstudio":
            case "mistral":
            case "deepseek":
            case "xai":
                return "custom";
            default:
                return DefaultProvider;
        }
    }

    private string GetDefaultModelForProvider(string provider)
    {
        switch (provider)
        {
            case "gemini": return DefaultGeminiModel;
            case "openai": return DefaultOpenAiModel;
            case "anthropic": return DefaultAnthropicModel;
            case "openrouter": return DefaultOpenRouterModel;
            case "groq": return DefaultGroqModel;
            case "ollama": return DefaultOllamaModel;
            default: return DefaultGeminiModel;
        }
    }

    private string NormalizeMemoryMode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "channel";
        switch (raw.Trim().ToLowerInvariant())
        {
            case "none":
            case "off":
            case "disabled":
            case "0":
                return "none";
            case "user":
            case "per-user":
            case "peruser":
                return "user";
            default:
                return "channel";
        }
    }

    private string NormalizeAllowedRoles(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "everyone";
        switch (raw.Trim().ToLowerInvariant())
        {
            case "sub":
            case "subs":
            case "subscriber":
            case "subscribers":
                return "subscriber";
            case "vip":
            case "vips":
                return "vip";
            case "mod":
            case "mods":
            case "moderator":
            case "moderators":
                return "mod";
            case "broadcaster":
            case "streamer":
            case "owner":
                return "broadcaster";
            default:
                return "everyone";
        }
    }

    private string FormatRoleLabel(string normalizedRole)
    {
        switch (normalizedRole)
        {
            case "subscriber": return "Subscriber / VIP / Mod";
            case "vip": return "VIP / Mod";
            case "mod": return "Moderator / Broadcaster";
            case "broadcaster": return "Broadcaster";
            default: return "Everyone";
        }
    }

    private bool IsAiChatRuntimeEnabled(bool configDefault)
    {
        string rt = GetGlobalStringRaw(VarRuntimeEnabled);
        if (!string.IsNullOrEmpty(rt))
            return ParseBoolString(rt, configDefault);
        return configDefault;
    }

    private void SyncSettingsFromArgs(string lang)
    {
        SyncSingleArg("aiChatProvider", VarProvider);
        SyncSingleArg("aiChatModel", VarModel);
        SyncSingleArg("aiChatFallbackModel", VarFallbackModel);
        SyncSingleArg("aiChatApiUrl", VarApiUrl);
        SyncSingleArg("aiChatAllowInsecureLocalHttp", VarAllowInsecureLocalHttp);
        SyncSingleArg("aiChatSystemPrompt", VarSystemPrompt);
        SyncSingleArg("aiChatTemperature", VarTemperature);
        SyncSingleArg("aiChatMaxOutputTokens", VarMaxOutputTokens);
        SyncSingleArg("aiChatGeminiThinkingBudget", VarGeminiThinkingBudget);
        SyncSingleArg("aiChatMemoryMode", VarMemoryMode);
        SyncSingleArg("aiChatMemoryTurns", VarMemoryTurns);
        SyncSingleArg("aiChatMentionUser", VarMentionUser);
        SyncSingleArg("aiChatStripMarkdown", VarStripMarkdown);
        SyncSingleArg("aiChatMaxChatMessages", VarMaxChatMessages);
        SyncSingleArg("aiChatTimeoutSeconds", VarTimeoutSeconds);
        SyncSingleArg("aiChatEnabled", VarEnabled);
        SyncSingleArg("aiChatAllowedRoles", VarAllowedRoles);
        SyncSingleArg("aiChatGlobalCooldownSeconds", VarGlobalCooldownSeconds);
        SyncSingleArg("aiChatUserCooldownSeconds", VarUserCooldownSeconds);
        SyncSingleArg("aiChatModBypassCooldown", VarModBypassCooldown);
        SyncSingleArg("aiChatMaxDailyRequests", VarMaxDailyRequests);
        SyncSingleArg("aiChatMaxPromptLength", VarMaxPromptLength);
        SyncSingleArg("aiChatCheckForUpdates", VarCheckForUpdates);
        SyncSingleArg("aiChatUpdateNotifyChat", VarUpdateNotifyChat);

        // Performance rule (streamerbot-updater-i18n): Only persist custom message keys when language == "custom"
        if (NormalizeLanguage(lang) == "custom")
        {
            string[] customKeys = GetAllMessageKeys();
            for (int i = 0; i < customKeys.Length; i++)
            {
                string key = customKeys[i];
                string val = GetArgStringRaw(key);
                if (!string.IsNullOrEmpty(val))
                    SetVar(GlobalPrefix + key, val);
            }
        }
    }

    private void SyncSingleArg(string argName, string globalVarName)
    {
        if (CPH.TryGetArg(argName, out object obj) && obj != null)
            SetVar(globalVarName, obj.ToString());
    }

    // =========================================================================
    // COOLDOWN, DAILY CAP & CONVERSATION MEMORY (CALLED UNDER StateLock)
    // =========================================================================
    private void EnsureDailyCounterCurrentLocked(DateTime nowUtc)
    {
        string today = nowUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string storedDate = GetGlobalStringRaw(VarDailyDateUtc);
        if (!string.Equals(storedDate, today, StringComparison.Ordinal))
        {
            SetVar(VarDailyDateUtc, today);
            SetVar(VarDailyRequests, "0");
            SetVar(VarDailyInputTokens, "0");
            SetVar(VarDailyOutputTokens, "0");
        }
    }

    private int GetRemainingGlobalCooldownLocked(DateTime nowUtc, int cooldownSec)
    {
        if (cooldownSec <= 0) return 0;
        string raw = GetGlobalStringRaw(VarLastGlobalIso);
        if (TryParseIsoUtc(raw, out DateTime lastUtc))
        {
            double elapsed = (nowUtc - lastUtc).TotalSeconds;
            if (elapsed >= 0 && elapsed < cooldownSec)
                return (int)Math.Ceiling(cooldownSec - elapsed);
        }
        return 0;
    }

    private int GetRemainingUserCooldownLocked(string userKey, DateTime nowUtc, int cooldownSec)
    {
        if (cooldownSec <= 0 || string.IsNullOrEmpty(userKey)) return 0;
        if (UserCooldownMap.TryGetValue(userKey, out DateTime lastUtc))
        {
            double elapsed = (nowUtc - lastUtc).TotalSeconds;
            if (elapsed >= 0 && elapsed < cooldownSec)
                return (int)Math.Ceiling(cooldownSec - elapsed);
        }
        return 0;
    }

    private void RecordCooldownsLocked(string userKey, DateTime nowUtc)
    {
        SetVar(VarLastGlobalIso, nowUtc.ToString("o", CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(userKey))
        {
            if (UserCooldownMap.Count >= MaxTrackedUserCooldowns)
                PruneOldCooldownsLocked(nowUtc);
            UserCooldownMap[userKey] = nowUtc;
        }
    }

    private void PruneOldCooldownsLocked(DateTime nowUtc)
    {
        var expired = new List<string>();
        foreach (KeyValuePair<string, DateTime> kv in UserCooldownMap)
        {
            if ((nowUtc - kv.Value).TotalMinutes >= 60)
                expired.Add(kv.Key);
        }
        for (int i = 0; i < expired.Count; i++)
            UserCooldownMap.Remove(expired[i]);

        if (UserCooldownMap.Count >= MaxTrackedUserCooldowns)
            UserCooldownMap.Clear();
    }

    private void RecordUsageLocked(int inputTokens, int outputTokens)
    {
        int dailyReq = GetGlobalInt(VarDailyRequests, 0) + 1;
        int totalReq = GetGlobalInt(VarTotalRequests, 0) + 1;
        int dailyIn = GetGlobalInt(VarDailyInputTokens, 0) + Math.Max(0, inputTokens);
        int dailyOut = GetGlobalInt(VarDailyOutputTokens, 0) + Math.Max(0, outputTokens);
        int totalIn = GetGlobalInt(VarTotalInputTokens, 0) + Math.Max(0, inputTokens);
        int totalOut = GetGlobalInt(VarTotalOutputTokens, 0) + Math.Max(0, outputTokens);

        SetVar(VarDailyRequests, dailyReq.ToString(CultureInfo.InvariantCulture));
        SetVar(VarTotalRequests, totalReq.ToString(CultureInfo.InvariantCulture));
        SetVar(VarDailyInputTokens, dailyIn.ToString(CultureInfo.InvariantCulture));
        SetVar(VarDailyOutputTokens, dailyOut.ToString(CultureInfo.InvariantCulture));
        SetVar(VarTotalInputTokens, totalIn.ToString(CultureInfo.InvariantCulture));
        SetVar(VarTotalOutputTokens, totalOut.ToString(CultureInfo.InvariantCulture));
    }

    private List<ChatTurn> LoadMemorySnapshotLocked(string memoryMode, string userKey, int maxTurns)
    {
        var result = new List<ChatTurn>();
        if (memoryMode == "none" || maxTurns <= 0)
            return result;

        string varName = GetMemoryVarName(memoryMode, userKey);
        if (string.IsNullOrEmpty(varName))
            return result;

        string rawJson = GetGlobalStringRaw(varName);
        if (string.IsNullOrWhiteSpace(rawJson))
            return result;

        try
        {
            List<ChatTurn> parsed = JsonConvert.DeserializeObject<List<ChatTurn>>(rawJson);
            if (parsed == null) return result;
            int maxMessages = maxTurns * 2;
            int start = Math.Max(0, parsed.Count - maxMessages);
            for (int i = start; i < parsed.Count; i++)
            {
                if (parsed[i] != null && !string.IsNullOrEmpty(parsed[i].content))
                    result.Add(parsed[i]);
            }
        }
        catch
        {
            // Ignore corrupted memory JSON and start fresh
        }
        return result;
    }

    private void AppendMemoryTurnLocked(string memoryMode, string userKey, int maxTurns, string userName, string prompt, string reply)
    {
        if (memoryMode == "none" || maxTurns <= 0)
            return;

        string varName = GetMemoryVarName(memoryMode, userKey);
        if (string.IsNullOrEmpty(varName))
            return;

        List<ChatTurn> list = LoadMemorySnapshotLocked(memoryMode, userKey, maxTurns);
        list.Add(new ChatTurn { role = "user", content = FormatPromptWithUserContext(memoryMode, userName, prompt) });
        list.Add(new ChatTurn { role = "assistant", content = reply });

        int maxMessages = maxTurns * 2;
        if (list.Count > maxMessages)
        {
            int removeCount = list.Count - maxMessages;
            list.RemoveRange(0, removeCount);
        }

        SetVar(varName, JsonConvert.SerializeObject(list));

        if (memoryMode == "user")
            TrackUserMemoryKeyLocked(varName);
    }

    private void TrackUserMemoryKeyLocked(string varName)
    {
        List<string> keys = LoadTrackedUserMemoryKeysLocked();
        bool exists = false;
        for (int i = 0; i < keys.Count; i++)
        {
            if (string.Equals(keys[i], varName, StringComparison.Ordinal))
            {
                exists = true;
                break;
            }
        }
        if (!exists)
        {
            keys.Add(varName);
            while (keys.Count > MaxTrackedUserMemories)
            {
                string oldest = keys[0];
                keys.RemoveAt(0);
                SetVar(oldest, "[]");
            }
            SetVar(VarMemoryUserKeys, JsonConvert.SerializeObject(keys));
        }
    }

    private List<string> LoadTrackedUserMemoryKeysLocked()
    {
        string raw = GetGlobalStringRaw(VarMemoryUserKeys);
        if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
        try
        {
            List<string> parsed = JsonConvert.DeserializeObject<List<string>>(raw);
            return parsed ?? new List<string>();
        }
        catch { return new List<string>(); }
    }

    private void ClearAllMemoryLocked()
    {
        SetVar(VarMemoryChannel, "[]");
        List<string> keys = LoadTrackedUserMemoryKeysLocked();
        for (int i = 0; i < keys.Count; i++)
        {
            if (!string.IsNullOrEmpty(keys[i]))
                SetVar(keys[i], "[]");
        }
        SetVar(VarMemoryUserKeys, "[]");
    }

    private string GetMemoryVarName(string memoryMode, string userKey)
    {
        if (memoryMode == "channel") return VarMemoryChannel;
        if (memoryMode == "user" && !string.IsNullOrEmpty(userKey))
            return VarMemoryUserPrefix + SanitizeKeySegment(userKey);
        return "";
    }

    private string FormatPromptWithUserContext(string memoryMode, string userName, string prompt)
    {
        if (memoryMode == "channel" && !string.IsNullOrEmpty(userName))
            return SanitizeUserName(userName) + ": " + prompt;
        return prompt;
    }

    // =========================================================================
    // OUTPUT FORMATTING & CHAT CHUNKING
    // =========================================================================
    private string FormatAiReply(string rawReply, bool stripMarkdown)
    {
        if (string.IsNullOrWhiteSpace(rawReply)) return "";
        string text = StripControlChars(rawReply).Trim();

        if (stripMarkdown)
        {
            try
            {
                text = MarkdownCodeBlockRegex.Replace(text, " ");
                text = MarkdownLinkRegex.Replace(text, "$1");
            }
            catch { }

            text = text.Replace("**", "")
                       .Replace("__", "")
                       .Replace("`", "");
        }

        try
        {
            text = MultiWhitespaceRegex.Replace(text, " ");
        }
        catch { }

        return text.Trim();
    }

    private void SendAiReplyToChat(string reply, string userName, bool mentionUser, int maxMessages)
    {
        string prefix = mentionUser && !string.IsNullOrEmpty(userName)
            ? "@" + SanitizeUserName(userName) + " "
            : "";

        string combined = prefix + reply;
        if (combined.Length <= MaxChatMessageLength || maxMessages <= 1)
        {
            SafeSendMessage(TruncateWithEllipsis(combined, MaxChatMessageLength));
            return;
        }

        // Split into up to maxMessages (max 2) on clean word boundaries
        List<string> chunks = SplitChatChunks(combined, MaxChatMessageLength, maxMessages);
        for (int i = 0; i < chunks.Count; i++)
        {
            SafeSendMessage(chunks[i]);
        }
    }

    private List<string> SplitChatChunks(string text, int maxLen, int maxChunks)
    {
        var chunks = new List<string>();
        string remaining = text.Trim();

        while (!string.IsNullOrEmpty(remaining) && chunks.Count < maxChunks)
        {
            if (remaining.Length <= maxLen || chunks.Count == maxChunks - 1)
            {
                chunks.Add(TruncateWithEllipsis(remaining, maxLen));
                break;
            }

            int splitIdx = remaining.LastIndexOf(' ', maxLen - 1);
            if (splitIdx < maxLen / 2)
                splitIdx = maxLen;

            chunks.Add(remaining.Substring(0, splitIdx).Trim());
            remaining = remaining.Substring(splitIdx).Trim();
        }
        return chunks;
    }

    private string TruncateWithEllipsis(string text, int maxLen)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxLen) return text;
        if (maxLen <= 3) return text.Substring(0, maxLen);
        int cut = text.LastIndexOf(' ', maxLen - 3);
        if (cut < maxLen / 2) cut = maxLen - 3;
        return text.Substring(0, cut).TrimEnd() + "...";
    }

    // =========================================================================
    // PERMISSION CHECKS (DEFENSE-IN-DEPTH)
    // NOTE: Streamer.bot Twitch 'Command Triggered' does NOT populate %isBroadcaster%!
    //       Always check Shared Chat guest flag, role=4, %broadcastUserId%/Name/User,
    //       and CPH.TwitchGetBroadcaster() fallback.
    // =========================================================================
    private bool IsEditorTestContext()
    {
        string user = GetArgString("user");
        string userName = GetArgString("userName");
        string userId = GetArgString("userId");
        string msgId = GetArgString("msgId");
        return string.IsNullOrEmpty(user) &&
               string.IsNullOrEmpty(userName) &&
               string.IsNullOrEmpty(userId) &&
               string.IsNullOrEmpty(msgId);
    }

    private bool IsCurrentUserBroadcaster()
    {
        // Shared Chat safety (Streamer.bot v1.0+): never treat a guest channel's broadcaster as our broadcaster
        if (GetArgBool("isFromSharedChatGuest"))
            return false;

        // 1. Explicit boolean flags (YouTube isOwner, custom/test triggers)
        if (GetArgBool("isBroadcaster") || GetArgBool("isOwner") || GetArgBool("isChannelOwner"))
            return true;

        // 2. Streamer.bot Twitch/Kick role argument (4 = Broadcaster, 3 = Moderator, 2 = VIP, 1 = Viewer)
        string role = GetArgString("role");
        if (role == "4" || string.Equals(role, "broadcaster", StringComparison.OrdinalIgnoreCase))
            return true;

        // 3. Streamer.bot Command Triggered broadcaster variables (%broadcastUserId%, %broadcastUserName%, %broadcastUser%)
        string userId = GetArgString("userId");
        string userLogin = GetArgString("userName");
        string userDisplay = GetArgString("user");
        string effectiveLogin = !string.IsNullOrEmpty(userLogin) ? userLogin : userDisplay;

        string bcId = GetArgString("broadcastUserId");
        string bcLogin = GetArgString("broadcastUserName");
        string bcDisplay = GetArgString("broadcastUser");

        if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bcId))
            return string.Equals(userId, bcId, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(effectiveLogin) && !string.IsNullOrEmpty(bcLogin))
            return string.Equals(effectiveLogin, bcLogin, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bcDisplay))
            return string.Equals(userDisplay, bcDisplay, StringComparison.OrdinalIgnoreCase);

        // 4. Fallback: query connected Twitch broadcaster directly via CPH.TwitchGetBroadcaster()
        return IsConnectedTwitchBroadcaster(userId, effectiveLogin, userDisplay);
    }

    protected virtual bool IsConnectedTwitchBroadcaster(string userId, string userLogin, string userDisplay)
    {
        try
        {
            string source = GetArgString("commandSource").ToLowerInvariant();
            if (!string.IsNullOrEmpty(source) && source != "twitch")
                return false;

            var bc = CPH.TwitchGetBroadcaster();
            if (bc == null)
                return false;

            if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(bc.UserId))
                return string.Equals(userId, bc.UserId, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userLogin) && !string.IsNullOrEmpty(bc.UserLogin))
                return string.Equals(userLogin, bc.UserLogin, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(userDisplay) && !string.IsNullOrEmpty(bc.UserName))
                return string.Equals(userDisplay, bc.UserName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} TwitchGetBroadcaster fallback failed: {SanitizeLogText(ex.Message)}");
        }
        return false;
    }

    private bool IsCurrentUserMod()
    {
        if (GetArgBool("isFromSharedChatGuest"))
            return false;

        if (GetArgBool("isMod") || GetArgBool("isModerator"))
            return true;

        string role = GetArgString("role");
        return role == "3" ||
               string.Equals(role, "moderator", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "mod", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsCurrentUserVip()
    {
        if (GetArgBool("isFromSharedChatGuest"))
            return false;

        if (GetArgBool("isVip"))
            return true;

        string role = GetArgString("role");
        return role == "2" || string.Equals(role, "vip", StringComparison.OrdinalIgnoreCase);
    }

    private bool HasBroadcasterPermission(out string displayUser)
    {
        displayUser = ResolveDisplayUserName();
        if (IsEditorTestContext()) return true;
        return IsCurrentUserBroadcaster();
    }

    private bool HasAdminPermission(out string displayUser)
    {
        displayUser = ResolveDisplayUserName();
        if (IsEditorTestContext()) return true;
        return IsCurrentUserBroadcaster() || IsCurrentUserMod();
    }

    private bool HasAllowedRole(string allowedRoles)
    {
        if (allowedRoles == "everyone") return true;
        if (IsEditorTestContext()) return true;

        bool isBroadcaster = IsCurrentUserBroadcaster();
        bool isMod = IsCurrentUserMod();
        bool isVip = IsCurrentUserVip();
        bool isSub = !GetArgBool("isFromSharedChatGuest") && GetArgBool("isSubscribed");

        switch (allowedRoles)
        {
            case "broadcaster": return isBroadcaster;
            case "mod": return isBroadcaster || isMod;
            case "vip": return isBroadcaster || isMod || isVip;
            case "subscriber": return isBroadcaster || isMod || isVip || isSub;
            default: return true;
        }
    }

    private string ResolveDisplayUserName()
    {
        string u = GetArgString("user");
        if (!string.IsNullOrEmpty(u)) return u;
        u = GetArgString("userName");
        if (!string.IsNullOrEmpty(u)) return u;
        return "Broadcaster";
    }

    private string ResolveUserCooldownKey(string fallbackName)
    {
        string id = GetArgString("userId");
        if (!string.IsNullOrEmpty(id)) return id;
        string userName = GetArgString("userName");
        if (!string.IsNullOrEmpty(userName)) return userName.ToLowerInvariant();
        return !string.IsNullOrEmpty(fallbackName) ? fallbackName.ToLowerInvariant() : "editor";
    }

    // =========================================================================
    // GITHUB UPDATE CHECKER (DUAL-CHANNEL STABLE/DEV + ROLLBACK) & 1-CLICK DOWNLOADER
    // =========================================================================
    private string NormalizeUpdateChannel(string raw)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            string s = raw.Trim().ToLowerInvariant();
            if (s == "dev" || s == "beta" || s == "nightly") return "dev";
            if (s == "stable" || s == "release" || s == "main") return "stable";
        }
        return ScriptVersion.IndexOf("-dev", StringComparison.OrdinalIgnoreCase) >= 0 ? "dev" : "stable";
    }

    private string GetConfiguredUpdateChannel()
    {
        string argCh = GetArgString("aiChatUpdateChannel");
        if (!string.IsNullOrEmpty(argCh))
            return NormalizeUpdateChannel(argCh);

        if (HasSettingsFile())
        {
            AiPluginSettings s = LoadSettingsFromDiskCached();
            if (s != null && !string.IsNullOrWhiteSpace(s.UpdateChannel))
                return NormalizeUpdateChannel(s.UpdateChannel);
        }

        string g = GetGlobalStringRaw(VarUpdateChannel);
        if (!string.IsNullOrEmpty(g))
            return NormalizeUpdateChannel(g);

        return ScriptVersion.IndexOf("-dev", StringComparison.OrdinalIgnoreCase) >= 0 ? "dev" : "stable";
    }

    private bool IsSafeCommitSha(string sha)
    {
        return !string.IsNullOrWhiteSpace(sha) && StrictCommitShaRegex.IsMatch(sha.Trim());
    }

    private bool IsSafeUpdateFolderName(string folderName)
    {
        return !string.IsNullOrWhiteSpace(folderName) && StrictUpdateFolderRegex.IsMatch(folderName.Trim());
    }

    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport, out string channelOverride)
    {
        forceDownload = false;
        fullImport = false;
        channelOverride = "";
        if (string.IsNullOrWhiteSpace(rawInput)) return;
        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
            else if (p == "stable") channelOverride = "stable";
            else if (p == "dev") channelOverride = "dev";
        }
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false, string channelOverride = "")
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("aiChatMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        string channel = !string.IsNullOrEmpty(channelOverride)
            ? NormalizeUpdateChannel(channelOverride)
            : GetConfiguredUpdateChannel();
        bool allowDowngrade = string.Equals(channelOverride, "stable", StringComparison.OrdinalIgnoreCase);

        if (channel == "dev")
        {
            HandleGetUpdateDevChannel(lang, forceDownload, fullImport, out _, out _);
            return;
        }

        HandleGetUpdateStableChannel(lang, forceDownload, fullImport, allowDowngrade, sendChat: true, out _, out _);
    }

    private bool HandleGetUpdateStableChannel(string lang, bool forceDownload, bool fullImport, bool allowDowngrade, bool sendChat, out string downloadedVersion, out string statusSummary)
    {
        downloadedVersion = ScriptVersion;
        statusSummary = "";
        string cleanLatest = ScriptVersion;
        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                statusSummary = "GitHub-Release konnte nicht abgefragt werden.";
                CPH.LogWarn($"{LogTag} Update download aborted: could not query GitHub latest release.");
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");

            cleanLatest = NormalizeVersionString(tagName);
            downloadedVersion = cleanLatest;
            if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
            {
                statusSummary = "Ungültiger Release-Tag von GitHub.";
                CPH.LogWarn($"{LogTag} Update download aborted: invalid tag_name '{SanitizeLogText(tagName)}'.");
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", ScriptVersion)
                        .Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarScriptVersion, ScriptVersion);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
            SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

            if (!updateAvailable && !forceDownload && !allowDowngrade)
            {
                statusSummary = $"Bereits aktuell (v{ScriptVersion}, neuestes Stable: v{cleanLatest}).";
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                return true;
            }

            string targetFileKind = fullImport ? "import" : "update";
            string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), targetFileKind + ".sb");
            string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);

            if (string.IsNullOrEmpty(importContent) && !fullImport)
            {
                CPH.LogInfo($"{LogTag} No update.sb found for {SanitizeLogText(tagName)}, falling back to full import.sb.");
                targetFileKind = "import";
                rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(tagName), "import.sb");
                importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
            }

            if (string.IsNullOrEmpty(importContent))
            {
                statusSummary = $"Download von {targetFileKind}.sb (v{cleanLatest}) fehlgeschlagen.";
                CPH.LogError($"{LogTag} Failed to download {targetFileKind}.sb from {SanitizeLogText(rawUrl)}");
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            return SaveValidatedUpdatePackage(importContent, tagName, cleanLatest, targetFileKind, cleanLatest, releaseUrl, lang, sendChat, out statusSummary);
        }
        catch (Exception ex)
        {
            statusSummary = "Download-Fehler: " + SanitizeLogText(ex.Message);
            CPH.LogError($"{LogTag} Update download error: {SanitizeLogText(ex.Message)}");
            if (sendChat)
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
            return false;
        }
    }

    private bool HandleGetUpdateDevChannel(string lang, bool forceDownload, bool fullImport, out string downloadedLabel, out string statusSummary, bool sendChat = true)
    {
        downloadedLabel = "dev";
        statusSummary = "";
        try
        {
            string json = FetchLatestReleaseJson(GitHubDevCommitUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                statusSummary = "Dev-Branch-Commit konnte nicht abgefragt werden.";
                CPH.LogWarn($"{LogTag} Dev update download aborted: could not query GitHub dev commit.");
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            JObject obj = JObject.Parse(json);
            string fullSha = obj["sha"] != null ? obj["sha"].ToString().Trim() : "";
            if (!IsSafeCommitSha(fullSha))
            {
                statusSummary = "Ungültige Commit-SHA vom dev-Branch.";
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", "dev")
                        .Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            string shortSha = fullSha.Substring(0, 7).ToLowerInvariant();
            string folderName = "dev-" + shortSha;
            string displayVer = ScriptVersion + " (" + shortSha + ")";
            downloadedLabel = displayVer;
            string commitUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : GitHubDevBranchUrl);

            SetVar(VarLatestDevCommitSha, shortSha);
            SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

            string targetFileKind = fullImport ? "import" : "update";
            string rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, "dev", targetFileKind + ".sb");
            string importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
            if (string.IsNullOrEmpty(importContent) && !fullImport)
            {
                targetFileKind = "import";
                rawUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, "dev", "import.sb");
                importContent = DownloadImportString(rawUrl, UpdateDownloadTimeoutMs);
            }

            if (string.IsNullOrEmpty(importContent))
            {
                statusSummary = $"Download von {targetFileKind}.sb (dev-{shortSha}) fehlgeschlagen.";
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", displayVer)
                        .Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            bool ok = SaveValidatedUpdatePackage(importContent, "dev", folderName, targetFileKind, displayVer, commitUrl, lang, sendChat, out statusSummary);
            if (ok)
            {
                SetVar(GlobalPrefix + "installed_dev_sha", shortSha);
                SetVar(VarLastDevCommitSha, shortSha);
                SetVar(VarUpdateAvailable, "false");
            }
            return ok;
        }
        catch (Exception ex)
        {
            statusSummary = "Dev-Download-Fehler: " + SanitizeLogText(ex.Message);
            CPH.LogError($"{LogTag} Dev update download error: {SanitizeLogText(ex.Message)}");
            if (sendChat)
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", downloadedLabel)
                    .Replace("%currentVersion%", ScriptVersion));
            return false;
        }
    }

    private string _lastDownloadedUpdatePath = "";

    private bool SaveValidatedUpdatePackage(string importContent, string refForRaw, string folderName, string targetFileKind, string displayVersion, string releaseUrl, string lang, bool sendChat, out string statusSummary)
    {
        statusSummary = "";
        importContent = importContent.Trim();
        if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
        {
            statusSummary = "Integritätsprüfung fehlgeschlagen: " + SanitizeLogText(validationError);
            CPH.LogError($"{LogTag} Downloaded {targetFileKind}.sb failed integrity check: {SanitizeLogText(validationError)}");
            if (sendChat)
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", displayVersion)
                    .Replace("%currentVersion%", ScriptVersion));
            return false;
        }

        if (RequireSha256Verification)
        {
            string shaFileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string sumsUrl = string.Format(CultureInfo.InvariantCulture, GitHubRawFileUrlTemplate, Uri.EscapeDataString(refForRaw), Sha256SumsFileName);
            string sumsContent = DownloadImportString(sumsUrl, UpdateCheckTimeoutMs);
            if (!VerifyPayloadSha256(importContent, shaFileName, sumsContent, out string shaError))
            {
                statusSummary = "SHA-256-Prüfung fehlgeschlagen: " + SanitizeLogText(shaError);
                CPH.LogError($"{LogTag} SHA-256 verification failed for {shaFileName} ({SanitizeLogText(refForRaw)}): {SanitizeLogText(shaError)}");
                if (sendChat)
                    SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                        .Replace("%latestVersion%", displayVersion)
                        .Replace("%currentVersion%", ScriptVersion));
                return false;
            }
        }

        if (!IsSafeUpdateFolderName(folderName))
        {
            statusSummary = "Ungültiger Zielordnername.";
            return false;
        }

        EnsurePluginDirectoryAndReadmeLink();

        string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
        string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(folderName));
        string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? updatesBaseDir
            : updatesBaseDir + Path.DirectorySeparatorChar;
        if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
        {
            statusSummary = "Sicherheitsabbruch: Zielpfad außerhalb des Update-Ordners.";
            CPH.LogError($"{LogTag} Update download aborted: resolved version directory escaped updates directory.");
            if (sendChat)
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", displayVersion)
                    .Replace("%currentVersion%", ScriptVersion));
            return false;
        }

        Directory.CreateDirectory(versionDir);
        string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
        string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

        string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
            ? versionDir
            : versionDir + Path.DirectorySeparatorChar;
        if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            statusSummary = "Sicherheitsabbruch: Dateipfad ungültig.";
            return false;
        }

        File.WriteAllText(filePath, importContent, Encoding.ASCII);
        _lastDownloadedUpdatePath = filePath;

        bool copiedToClipboard = TryCopyToClipboard(importContent);
        CPH.LogInfo($"{LogTag} Downloaded v{displayVersion} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {copiedToClipboard}).");

        string safePath = FormatChatSafePath(filePath, false);
        statusSummary = copiedToClipboard
            ? $"Gespeichert ({safePath}) & in Zwischenablage kopiert! In Streamer.bot: Import → Strg+V."
            : $"Gespeichert unter {safePath} (Inhalt kopieren → Streamer.bot → Import).";

        if (sendChat)
        {
            string templateKey = copiedToClipboard ? "aiChatMsgUpdateDownloadSuccess" : "aiChatMsgUpdateDownloadFileOnly";
            SafeSendMessage(Msg(templateKey, lang)
                .Replace("%latestVersion%", displayVersion)
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%filePath%", safePath)
                .Replace("%url%", releaseUrl));
        }
        return true;
    }

    private void TryRunScheduledUpdateCheck(string lang)
    {
        try
        {
            bool defaultCheck = HasSettingsFile() ? LoadSettingsFromDiskCached().CheckForUpdates : true;
            if (!IsConfigBoolTrue("aiChatCheckForUpdates", VarCheckForUpdates, defaultCheck))
                return;

            string rawLastCheck = GetGlobalStringRaw(VarLastUpdateCheckIso);
            if (TryParseIsoUtc(rawLastCheck, out DateTime lastCheckUtc))
            {
                if ((GetUtcNow() - lastCheckUtc).TotalHours < UpdateCheckIntervalHours)
                    return;
            }

            RunUpdateCheck(lang, isManualCommand: false);
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Scheduled update check skipped: {SanitizeLogText(ex.Message)}");
        }
    }

    private void RunUpdateCheck(string lang, bool isManualCommand, string channelOverride = "")
    {
        string channel = !string.IsNullOrEmpty(channelOverride)
            ? NormalizeUpdateChannel(channelOverride)
            : GetConfiguredUpdateChannel();
        RunUpdateCheckCore(channel, lang, isManualCommand, sendChat: true, out _, out _, out _);
    }

    private bool RunUpdateCheckCore(string channel, string lang, bool isManualCommand, bool sendChat, out bool updateAvailable, out string latestLabel, out string statusSummary)
    {
        updateAvailable = false;
        latestLabel = ScriptVersion;
        statusSummary = "";
        channel = NormalizeUpdateChannel(channel);

        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        try
        {
            if (channel == "dev")
            {
                string json = FetchLatestReleaseJson(GitHubDevCommitUrl, UpdateCheckTimeoutMs);
                if (string.IsNullOrEmpty(json))
                {
                    statusSummary = "Dev-Update-Prüfung fehlgeschlagen (keine Antwort von GitHub).";
                    if (sendChat && isManualCommand)
                        SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                    return false;
                }

                JObject obj = JObject.Parse(json);
                string fullSha = obj["sha"] != null ? obj["sha"].ToString().Trim() : "";
                if (!IsSafeCommitSha(fullSha))
                {
                    statusSummary = "Ungültige Commit-SHA vom dev-Branch.";
                    return false;
                }

                string shortSha = fullSha.Substring(0, 7).ToLowerInvariant();
                string commitUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : GitHubDevBranchUrl);
                string lastKnownSha = GetGlobalStringRaw(GlobalPrefix + "installed_dev_sha").Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(lastKnownSha))
                    lastKnownSha = GetGlobalStringRaw(VarLastDevCommitSha).Trim().ToLowerInvariant();
                lastKnownSha = ResolveInstalledDevShaWithFolderFallback(lastKnownSha);
                updateAvailable = string.IsNullOrEmpty(lastKnownSha) || !string.Equals(lastKnownSha, shortSha, StringComparison.OrdinalIgnoreCase);
                latestLabel = ScriptVersion + " (" + shortSha + ")";

                SetVar(VarLatestDevCommitSha, shortSha);
                SetVar(VarLatestVersion, latestLabel);
                SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

                if (updateAvailable)
                {
                    statusSummary = $"Neuer Dev-Build verfügbar: {shortSha} (Kanal: dev).";
                    bool defaultNotify = HasSettingsFile() ? LoadSettingsFromDiskCached().UpdateNotifyChat : true;
                    if (sendChat && (isManualCommand || IsConfigBoolTrue("aiChatUpdateNotifyChat", VarUpdateNotifyChat, defaultNotify)))
                    {
                        SafeSendMessage(Msg("aiChatMsgUpdateAvailable", lang)
                            .Replace("%currentVersion%", ScriptVersion)
                            .Replace("%latestVersion%", latestLabel)
                            .Replace("%url%", commitUrl));
                    }
                }
                else
                {
                    statusSummary = $"Dev-Build ist aktuell ({shortSha}).";
                    if (sendChat && isManualCommand)
                    {
                        SafeSendMessage(Msg("aiChatMsgUpdateUpToDate", lang)
                            .Replace("%currentVersion%", ScriptVersion)
                            .Replace("%latestVersion%", latestLabel)
                            .Replace("%url%", commitUrl));
                    }
                }
                return true;
            }

            // Stable channel
            string relJson = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(relJson))
            {
                statusSummary = "Update-Prüfung fehlgeschlagen (keine Antwort von GitHub).";
                CPH.LogWarn($"{LogTag} Update check failed (no response). Current: v{ScriptVersion}");
                if (sendChat && isManualCommand)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            JObject relObj = JObject.Parse(relJson);
            string tagName = relObj["tag_name"] != null ? relObj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(relObj["html_url"] != null ? relObj["html_url"].ToString().Trim() : "");
            string cleanLatest = NormalizeVersionString(tagName);

            if (!IsSafeCleanVersion(cleanLatest))
            {
                statusSummary = "Ungültiger Release-Tag von GitHub.";
                CPH.LogWarn($"{LogTag} Invalid tag_name '{SanitizeLogText(tagName)}'.");
                if (sendChat && isManualCommand)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return false;
            }

            updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            latestLabel = cleanLatest;
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

            if (updateAvailable)
            {
                statusSummary = $"Update verfügbar! Aktuell: v{ScriptVersion} → Neu: v{cleanLatest}.";
                CPH.LogWarn($"{LogTag} Update available! Current: v{ScriptVersion} -> Latest: v{cleanLatest} | {releaseUrl}");
                bool defaultNotify = HasSettingsFile() ? LoadSettingsFromDiskCached().UpdateNotifyChat : true;
                if (sendChat && (isManualCommand || IsConfigBoolTrue("aiChatUpdateNotifyChat", VarUpdateNotifyChat, defaultNotify)))
                {
                    SafeSendMessage(Msg("aiChatMsgUpdateAvailable", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
            else
            {
                statusSummary = $"Aktuell (v{ScriptVersion}, neuestes Stable: v{cleanLatest}).";
                CPH.LogInfo($"{LogTag} Up to date (v{ScriptVersion}, latest: v{cleanLatest}).");
                if (sendChat && isManualCommand)
                {
                    SafeSendMessage(Msg("aiChatMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            statusSummary = "Update-Prüfung fehlgeschlagen: " + SanitizeLogText(ex.Message);
            CPH.LogWarn($"{LogTag} Update check failed: {SanitizeLogText(ex.Message)}");
            if (sendChat && isManualCommand)
                SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
            return false;
        }
    }

    // =========================================================================
    // PROTECTED VIRTUAL HOOKS (FOR DETERMINISTIC C# UNIT TESTS)
    // =========================================================================
    protected virtual DateTime GetUtcNow() { return DateTime.UtcNow; }

    protected virtual string GetEnvironmentVariableValue(string name)
    {
        return Environment.GetEnvironmentVariable(name);
    }

    protected virtual string GetBaseDirectory()
    {
        return AppDomain.CurrentDomain.BaseDirectory;
    }

    protected virtual string GetPluginRootDirectory()
    {
        return Path.Combine(Path.Combine(GetBaseDirectory(), PluginsRootFolderName), GitHubRepoName);
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginUpdatesFolderName);
    }

    protected virtual string GetUpdateVersionDirectory(string folderName)
    {
        return Path.Combine(GetUpdateOutputDirectory(), folderName);
    }

    protected virtual string GetDataDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginDataFolderName);
    }

    protected virtual string GetApiKeyFilePath()
    {
        return Path.Combine(GetDataDirectory(), ApiKeyFileName);
    }

    protected virtual string GetGitHubTokenFilePath()
    {
        return Path.Combine(GetDataDirectory(), GitHubTokenFileName);
    }

    private void EnsurePluginDirectoryAndReadmeLink()
    {
        try
        {
            string pluginRoot = Path.GetFullPath(GetPluginRootDirectory());
            Directory.CreateDirectory(pluginRoot);

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            if (File.Exists(lnkPath))
                return;

            if (TryCreatePluginReadmeShortcut(pluginRoot, GitHubRepoUrl))
                return;

            string urlFallbackPath = Path.Combine(pluginRoot, PluginReadmeUrlFallbackFileName);
            if (!File.Exists(urlFallbackPath))
            {
                string content = "[InternetShortcut]\r\nURL=" + GitHubRepoUrl + "\r\n";
                File.WriteAllText(urlFallbackPath, content, new UTF8Encoding(false));
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not create plugin readme link: {SanitizeLogText(ex.Message)}");
        }
    }

    protected virtual bool TryCreatePluginReadmeShortcut(string pluginRoot, string repoUrl)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(pluginRoot) || string.IsNullOrWhiteSpace(repoUrl))
                return false;
            if (!repoUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                return false;

            string lnkPath = Path.Combine(pluginRoot, PluginReadmeLinkFileName);
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            if (string.IsNullOrEmpty(systemDir))
                return false;

            string psPath = Path.Combine(Path.Combine(Path.Combine(systemDir, "WindowsPowerShell"), "v1.0"), "powershell.exe");
            if (!File.Exists(psPath))
                return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = psPath,
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"$w = New-Object -ComObject WScript.Shell; $s = $w.CreateShortcut($env:SBOT_LNK_PATH); $s.TargetPath = Join-Path $env:SystemRoot 'explorer.exe'; $s.Arguments = $env:SBOT_LNK_URL; $s.Description = $env:SBOT_LNK_URL; $s.Save()\"",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.EnvironmentVariables["SBOT_LNK_PATH"] = lnkPath;
            startInfo.EnvironmentVariables["SBOT_LNK_URL"] = repoUrl;

            using (var process = Process.Start(startInfo))
            {
                if (process == null)
                    return false;
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0 && File.Exists(lnkPath);
            }
        }
        catch
        {
            return false;
        }
    }

    protected virtual string FetchLatestReleaseJson(string apiUrl, int timeoutMs)
    {
        return HttpGetBounded(apiUrl, "api.github.com", "application/vnd.github+json", timeoutMs, MaxReleaseJsonBytes);
    }

    protected virtual string DownloadImportString(string rawUrl, int timeoutMs)
    {
        return HttpGetBounded(rawUrl, "raw.githubusercontent.com", "text/plain", timeoutMs, MaxImportDownloadBytes);
    }

    protected virtual HttpPostResult SendAiHttpPost(string url, string jsonBody, Dictionary<string, string> headers, int timeoutMs)
    {
        try
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "POST";
            request.ContentType = "application/json; charset=utf-8";
            request.Accept = "application/json";
            request.UserAgent = "Streamer.bot-" + GitHubRepoName + "/" + ScriptVersion;
            request.AllowAutoRedirect = false;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null)
                        request.Headers[kv.Key] = kv.Value;
                }
            }

            byte[] payloadBytes = Encoding.UTF8.GetBytes(jsonBody ?? "{}");
            request.ContentLength = payloadBytes.Length;
            using (Stream reqStream = request.GetRequestStream())
            {
                reqStream.Write(payloadBytes, 0, payloadBytes.Length);
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            using (Stream respStream = response.GetResponseStream())
            {
                string body = respStream != null ? ReadStreamBoundedUtf8(respStream, MaxAiResponseBytes) : "";
                return new HttpPostResult { StatusCode = (int)response.StatusCode, Body = body };
            }
        }
        catch (WebException wex)
        {
            int statusCode = 0;
            string errorBody = "";
            try
            {
                var errResp = wex.Response as HttpWebResponse;
                if (errResp != null)
                {
                    statusCode = (int)errResp.StatusCode;
                    using (Stream errStream = errResp.GetResponseStream())
                    {
                        if (errStream != null)
                            errorBody = ReadStreamBoundedUtf8(errStream, 64 * 1024);
                    }
                    errResp.Dispose();
                }
            }
            catch { }

            return new HttpPostResult
            {
                StatusCode = statusCode,
                Body = errorBody,
                ErrorMessage = wex.Message
            };
        }
        catch (Exception ex)
        {
            return new HttpPostResult
            {
                StatusCode = 0,
                Body = "",
                ErrorMessage = ex.Message
            };
        }
    }

    protected virtual bool TryCopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        try
        {
            string systemDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string clipPath = !string.IsNullOrEmpty(systemDir) ? Path.Combine(systemDir, "clip.exe") : "clip.exe";
            if (!File.Exists(clipPath)) return false;

            var startInfo = new ProcessStartInfo
            {
                FileName = clipPath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true
            };
            using (var process = Process.Start(startInfo))
            {
                if (process == null) return false;
                using (StreamWriter writer = process.StandardInput) { writer.Write(text); }
                if (!process.WaitForExit(3000))
                {
                    try { process.Kill(); } catch { }
                    return false;
                }
                return process.ExitCode == 0;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Clipboard copy failed: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    // =========================================================================
    // SECURITY, HTTP & VALIDATION HELPERS
    // =========================================================================
    private string HttpGetBounded(string url, string expectedHost, string acceptHeader, int timeoutMs, int maxBytes)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsedUri) ||
                !string.Equals(parsedUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parsedUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError($"{LogTag} Blocked unexpected URL/host: '{SanitizeLogText(url)}'");
                return null;
            }

            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            var request = (HttpWebRequest)WebRequest.Create(parsedUri);
            request.Method = "GET";
            if (!string.IsNullOrEmpty(acceptHeader)) request.Accept = acceptHeader;
            request.UserAgent = "Streamer.bot-" + GitHubRepoName + "/" + ScriptVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;

            // Optional private-repo GitHub token: ONLY sent to whitelisted GitHub hosts, NEVER logged
            string ghToken = ResolveGitHubToken();
            if (!string.IsNullOrEmpty(ghToken) &&
                (string.Equals(expectedHost, "api.github.com", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(expectedHost, "raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
            {
                request.Headers["Authorization"] = "Bearer " + ghToken;
            }

            using (var response = (HttpWebResponse)request.GetResponse())
            {
                Uri finalUri = response.ResponseUri;
                if (finalUri == null ||
                    !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    (!string.Equals(finalUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase) &&
                     !finalUri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)))
                {
                    CPH.LogError($"{LogTag} Blocked unexpected HTTP redirect target.");
                    return null;
                }

                using (var responseStream = response.GetResponseStream())
                {
                    return responseStream == null ? "" : ReadStreamBoundedUtf8(responseStream, maxBytes);
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} HTTP GET failed for '{expectedHost}': {SanitizeLogText(ex.Message)}");
            LogGitHubTokenHint(ex);
            return null;
        }
    }

    // Private-repo hint: GitHub answers anonymous requests to private repos with 404 (or 401/403).
    private void LogGitHubTokenHint(Exception ex)
    {
        try
        {
            var webEx = ex as WebException;
            var httpResp = webEx != null ? webEx.Response as HttpWebResponse : null;
            if (httpResp == null)
                return;

            int code = (int)httpResp.StatusCode;
            if (code != 404 && code != 401 && code != 403)
                return;

            string tokenPath = GetGitHubTokenFilePath();
            if (string.IsNullOrEmpty(ResolveGitHubToken()))
            {
                CPH.LogWarn($"{LogTag} HINT: HTTP {code} from GitHub. If the repository '{GitHubRepoOwner}/{GitHubRepoName}' is PRIVATE, a GitHub token is required. " +
                    $"Create the file '{SanitizeLogText(tokenPath)}' (1 line: Fine-Grained PAT with 'Contents: Read-only' for this repo) " +
                    $"or set the environment variable '{GitHubTokenEnvVar}' and restart Streamer.bot.");
            }
            else
            {
                CPH.LogWarn($"{LogTag} HINT: HTTP {code} from GitHub although a token was found. Check that the token is valid, not expired, and has 'Contents: Read-only' access to '{GitHubRepoOwner}/{GitHubRepoName}'.");
            }
        }
        catch { }
    }

    private string ReadStreamBoundedUtf8(Stream stream, int maxBytes)
    {
        using (var ms = new MemoryStream())
        {
            byte[] buffer = new byte[8192];
            int totalRead = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                totalRead += read;
                if (totalRead > maxBytes)
                    throw new InvalidOperationException("HTTP response exceeded maximum allowed size.");
                ms.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    private bool VerifyPayloadSha256(string payloadText, string expectedFileName, string sha256SumsContent, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(sha256SumsContent))
        {
            error = "SHA256SUMS fehlt oder konnte nicht geladen werden.";
            return false;
        }

        string expectedHash = null;
        string[] lines = sha256SumsContent.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;

            int sep = line.IndexOfAny(new char[] { ' ', '\t' });
            if (sep <= 0)
                continue;

            string hashPart = line.Substring(0, sep).Trim().ToLowerInvariant();
            string namePart = line.Substring(sep).Trim().TrimStart('*');
            if (string.Equals(Path.GetFileName(namePart), expectedFileName, StringComparison.OrdinalIgnoreCase) &&
                hashPart.Length == 64)
            {
                expectedHash = hashPart;
                break;
            }
        }

        if (string.IsNullOrEmpty(expectedHash))
        {
            error = "Kein SHA-256-Eintrag für '" + expectedFileName + "' in SHA256SUMS gefunden.";
            return false;
        }

        using (var sha = SHA256.Create())
        {
            Func<string, string> computeHex = delegate (string txt)
            {
                byte[] h = sha.ComputeHash(new UTF8Encoding(false).GetBytes(txt ?? ""));
                var hex = new StringBuilder(64);
                for (int i = 0; i < h.Length; i++)
                    hex.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            };
            string rawPayload = payloadText ?? "";
            string actualHash = computeHex(rawPayload);
            bool matched = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched && !rawPayload.EndsWith("\n", StringComparison.Ordinal))
                matched = string.Equals(computeHex(rawPayload + "\n"), expectedHash, StringComparison.OrdinalIgnoreCase);
            if (!matched)
            {
                string trimmedPayload = rawPayload.Trim();
                if (trimmedPayload.Length != rawPayload.Length)
                    matched = string.Equals(computeHex(trimmedPayload), expectedHash, StringComparison.OrdinalIgnoreCase);
            }

            if (!matched)
            {
                error = "Hash-Abweichung für '" + expectedFileName + "' (erwartet: " + expectedHash.Substring(0, 12) + "..., erhalten: " + actualHash.Substring(0, 12) + "...).";
                return false;
            }
        }
        return true;
    }

    private bool ValidateStreamerBotImportPayload(string importContent, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(importContent) || !importContent.StartsWith("U0JBRR", StringComparison.Ordinal))
        {
            error = "Missing Streamer.bot SBAE header.";
            return false;
        }
        if (importContent.Length > MaxImportDownloadBytes)
        {
            error = "Import string exceeds maximum allowed length.";
            return false;
        }
        try
        {
            byte[] rawBytes = Convert.FromBase64String(importContent);
            if (rawBytes.Length < 14 ||
                rawBytes[0] != (byte)'S' || rawBytes[1] != (byte)'B' ||
                rawBytes[2] != (byte)'A' || rawBytes[3] != (byte)'E' ||
                rawBytes[4] != 0x1F || rawBytes[5] != 0x8B)
            {
                error = "Invalid SBAE/GZip binary header.";
                return false;
            }
            string jsonText;
            using (var inputMs = new MemoryStream(rawBytes, 4, rawBytes.Length - 4))
            using (var gzip = new GZipStream(inputMs, CompressionMode.Decompress))
            {
                jsonText = ReadStreamBoundedUtf8(gzip, MaxImportDecompressedBytes);
            }
            JObject parsed = JObject.Parse(jsonText);
            if (parsed["version"] == null || parsed["meta"] == null || parsed["data"] == null)
            {
                error = "Decompressed JSON missing required 'version', 'meta', or 'data' fields.";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private string FormatChatSafePath(string fullPath, bool isDirectory)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return isDirectory ? ".\\" : "";
        try
        {
            string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd('\\', '/');
            string baseDirRaw = GetBaseDirectory();
            if (!string.IsNullOrWhiteSpace(baseDirRaw))
            {
                string baseDir = Path.GetFullPath(baseDirRaw).TrimEnd('\\', '/');
                string basePrefix = baseDir + Path.DirectorySeparatorChar;
                if (normalizedTarget.StartsWith(basePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string rel = normalizedTarget.Substring(basePrefix.Length).Replace('/', '\\').Trim('\\');
                    string baseFolderName = Path.GetFileName(baseDir);
                    string combined = !string.IsNullOrEmpty(baseFolderName) ? ".\\" + baseFolderName + "\\" + rel : ".\\" + rel;
                    return isDirectory ? combined + "\\" : combined;
                }
            }
            if (isDirectory)
            {
                string leaf = Path.GetFileName(normalizedTarget);
                return !string.IsNullOrEmpty(leaf) ? ".\\" + leaf + "\\" : ".\\";
            }
            string fileName = Path.GetFileName(normalizedTarget);
            string parentDir = Path.GetDirectoryName(normalizedTarget);
            string parentName = !string.IsNullOrEmpty(parentDir) ? Path.GetFileName(parentDir.TrimEnd('\\', '/')) : "";
            return !string.IsNullOrEmpty(parentName) && !string.IsNullOrEmpty(fileName)
                ? ".\\" + parentName + "\\" + fileName
                : (!string.IsNullOrEmpty(fileName) ? ".\\" + fileName : ".\\");
        }
        catch { return isDirectory ? ".\\" + PluginsRootFolderName + "\\" + GitHubRepoName + "\\" : "update.sb"; }
    }

    private string ValidateReleaseUrl(string rawUrl)
    {
        if (!string.IsNullOrEmpty(rawUrl) &&
            rawUrl.StartsWith(GitHubReleaseUrlPrefix, StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri uri) &&
            string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return rawUrl;
        }
        return GitHubReleasesFallbackUrl;
    }

    private bool IsSafeTagName(string tagName)
    {
        return !string.IsNullOrEmpty(tagName) && tagName.Length <= 32 && StrictTagNameRegex.IsMatch(tagName);
    }

    private bool IsSafeCleanVersion(string cleanVersion)
    {
        return !string.IsNullOrEmpty(cleanVersion) && cleanVersion.Length <= 24 && StrictCleanVersionRegex.IsMatch(cleanVersion);
    }

    private bool IsManualUpdateRateLimited()
    {
        string raw = GetGlobalStringRaw(VarLastManualUpdateIso);
        if (TryParseIsoUtc(raw, out DateTime lastUtc))
        {
            double delta = (GetUtcNow() - lastUtc).TotalSeconds;
            return delta >= 0 && delta < ManualUpdateCooldownSeconds;
        }
        return false;
    }

    private string NormalizeVersionString(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        string s = raw.Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
        int idx = s.IndexOfAny(new char[] { '-', '+' });
        if (idx >= 0) s = s.Substring(0, idx);
        return s.Trim();
    }

    private bool IsNewerVersion(string currentRaw, string latestRaw)
    {
        return Version.TryParse(NormalizeVersionString(currentRaw), out Version cur) &&
               Version.TryParse(NormalizeVersionString(latestRaw), out Version lat) &&
               lat > cur;
    }

    private void SafeSendMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        string sanitized = StripControlChars(message).Trim();
        if (string.IsNullOrEmpty(sanitized)) return;
        if (sanitized.StartsWith("/", StringComparison.Ordinal) || sanitized.StartsWith(".", StringComparison.Ordinal))
            sanitized = LogTag + " " + sanitized;
        if (sanitized.Length > MaxChatMessageLength)
            sanitized = sanitized.Substring(0, MaxChatMessageLength);
        try { CPH.SendMessage(sanitized, true); }
        catch (Exception ex) { CPH.LogWarn($"{LogTag} SendMessage failed: {SanitizeLogText(ex.Message)}"); }
    }

    private string StripControlChars(string input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c == '\r' || c == '\n' || c == '\t')
                sb.Append(' ');
            else if (!char.IsControl(c))
                sb.Append(c);
        }
        return sb.ToString();
    }

    private string SanitizeLogText(string input)
    {
        string clean = StripControlChars(input).Trim();
        return clean.Length > 400 ? clean.Substring(0, 400) + "..." : clean;
    }

    private string SanitizeUserName(string userName)
    {
        string clean = StripControlChars(userName).Trim();
        if (string.IsNullOrEmpty(clean)) return "User";
        if (clean.Length > 40) clean = clean.Substring(0, 40);
        return clean;
    }

    private string SanitizeKeySegment(string input)
    {
        if (string.IsNullOrEmpty(input)) return "default";
        var sb = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length && sb.Length < 48; i++)
        {
            char c = input[i];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.Length > 0 ? sb.ToString() : "default";
    }

    // =========================================================================
    // ARGUMENT & GLOBAL VARIABLE ACCESSORS
    // =========================================================================
    private string GetArgString(string key)
    {
        if (CPH.TryGetArg(key, out object obj) && obj != null)
            return obj.ToString().Trim();
        return "";
    }

    private string GetArgStringRaw(string key)
    {
        if (CPH.TryGetArg(key, out object obj) && obj != null)
            return obj.ToString();
        return "";
    }

    private bool GetArgBool(string key)
    {
        if (CPH.TryGetArg(key, out object obj) && obj != null)
        {
            if (obj is bool b) return b;
            return ParseBoolString(obj.ToString(), false);
        }
        return false;
    }

    private string GetGlobalStringRaw(string key)
    {
        try
        {
            string val = CPH.GetGlobalVar<string>(key, true);
            return val != null ? val.Trim() : "";
        }
        catch { return ""; }
    }

    private string GetGlobalStringPreserveSpaces(string key)
    {
        try
        {
            string val = CPH.GetGlobalVar<string>(key, true);
            return val ?? "";
        }
        catch { return ""; }
    }

    private int GetGlobalInt(string key, int defaultValue)
    {
        string raw = GetGlobalStringRaw(key);
        int val;
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out val) ? val : defaultValue;
    }

    private void SetVar(string key, string value)
    {
        CPH.SetGlobalVar(key, value ?? "", true);
    }

    private string GetConfigString(string argKey, string globalKey, string defaultValue)
    {
        if (CPH.TryGetArg(argKey, out object obj) && obj != null)
        {
            string s = obj.ToString();
            if (!string.IsNullOrEmpty(s)) return s;
        }
        if (HasSettingsFile())
            return defaultValue;

        string saved = GetGlobalStringPreserveSpaces(globalKey);
        return !string.IsNullOrEmpty(saved) ? saved : defaultValue;
    }

    private bool IsConfigBoolTrue(string argKey, string globalKey, bool defaultValue)
    {
        if (CPH.TryGetArg(argKey, out object obj) && obj != null)
            return ParseBoolString(obj.ToString(), defaultValue);

        if (HasSettingsFile())
            return defaultValue;

        string saved = GetGlobalStringRaw(globalKey);
        if (!string.IsNullOrEmpty(saved))
            return ParseBoolString(saved, defaultValue);

        return defaultValue;
    }

    private int GetConfigInt(string argKey, string globalKey, int defaultValue, int min, int max)
    {
        string raw = GetConfigString(argKey, globalKey, "");
        int val;
        if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
            val = defaultValue;
        if (val < min) val = min;
        if (val > max) val = max;
        return val;
    }

    private double GetConfigDouble(string argKey, string globalKey, double defaultValue, double min, double max)
    {
        string raw = GetConfigString(argKey, globalKey, "").Trim().Replace(",", ".");
        double val;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out val))
            val = defaultValue;
        if (val < min) val = min;
        if (val > max) val = max;
        return val;
    }

    private bool ParseBoolString(string raw, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(raw)) return defaultValue;
        string s = raw.Trim().ToLowerInvariant();
        if (s == "true" || s == "1" || s == "yes" || s == "on" || s == "ja") return true;
        if (s == "false" || s == "0" || s == "no" || s == "off" || s == "nein") return false;
        return defaultValue;
    }

    private bool TryParseIsoUtc(string raw, out DateTime utc)
    {
        utc = DateTime.MinValue;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        return DateTime.TryParse(
            raw.Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out utc);
    }

    // =========================================================================
    // MULTILINGUAL SYSTEM (8 LANGUAGES + CUSTOM) & OS AUTO-DETECTION
    // =========================================================================
    protected virtual string GetOsCultureName()
    {
        try
        {
            string name = CultureInfo.CurrentUICulture != null ? CultureInfo.CurrentUICulture.Name : null;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            name = CultureInfo.InstalledUICulture != null ? CultureInfo.InstalledUICulture.Name : null;
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch { }
        return "en";
    }

    private string DetectSystemLanguage()
    {
        string raw = (GetOsCultureName() ?? "").Trim().ToLowerInvariant().Replace('_', '-');
        if (string.IsNullOrEmpty(raw)) return "en";
        if (raw.StartsWith("de")) return "de";
        if (raw.StartsWith("en")) return "en";
        if (raw.StartsWith("es")) return "es";
        if (raw.StartsWith("fr")) return "fr";
        if (raw.StartsWith("pt")) return "pt-br";
        if (raw.StartsWith("tr")) return "tr";
        if (raw.StartsWith("nl")) return "nl";
        if (raw.StartsWith("pl")) return "pl";
        return "en";
    }

    private string ResolveGuiLanguage(string configuredLang)
    {
        string lang = string.IsNullOrWhiteSpace(configuredLang)
            ? DetectSystemLanguage()
            : NormalizeLanguage(configuredLang);
        return lang == "custom" ? "en" : lang;
    }

    private int GetGuiLangIndex(string guiLang)
    {
        switch ((guiLang ?? "en").Trim().ToLowerInvariant())
        {
            case "de": return 0;
            case "en": return 1;
            case "es": return 2;
            case "fr": return 3;
            case "pt-br": return 4;
            case "tr": return 5;
            case "nl": return 6;
            case "pl": return 7;
            default: return 1;
        }
    }

    // Order: [0]=de, [1]=en, [2]=es, [3]=fr, [4]=pt-br, [5]=tr, [6]=nl, [7]=pl
    private static readonly Dictionary<string, string[]> GuiTexts = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["win.title"] = new[] { "AI Chat (!ai) — Einstellungen", "AI Chat (!ai) — Settings", "AI Chat (!ai) — Configuración", "AI Chat (!ai) — Paramètres", "AI Chat (!ai) — Configurações", "AI Chat (!ai) — Ayarlar", "AI Chat (!ai) — Instellingen", "AI Chat (!ai) — Ustawienia" },
        ["nav.tab0"] = new[] { "1. Provider & API", "1. Provider & API", "1. Proveedor y API", "1. Fournisseur & API", "1. Provedor e API", "1. Sağlayıcı & API", "1. Provider & API", "1. Dostawca i API" },
        ["nav.tab1"] = new[] { "2. Schutz & Chat", "2. Guardrails & Chat", "2. Protección y Chat", "2. Protection & Chat", "2. Proteção e Chat", "2. Koruma & Sohbet", "2. Bescherming & Chat", "2. Ochrona i Czat" },
        ["nav.tab2"] = new[] { "3. Sprache & Texte", "3. Language & Texts", "3. Idioma y textos", "3. Langue & Textes", "3. Idioma e textos", "3. Dil ve Metinler", "3. Taal & Teksten", "3. Język i teksty" },
        ["nav.tab3"] = new[] { "4. Update & Kanal", "4. Update & Channel", "4. Actualización y canal", "4. Mise à jour & Canal", "4. Atualização e canal", "4. Güncelleme & Kanal", "4. Update & Kanaal", "4. Aktualizacje i kanał" },
        ["nav.tab4"] = new[] { "5. System & Status", "5. System & Status", "5. Sistema y estado", "5. Système & Statut", "5. Sistema e status", "5. Sistem ve Durum", "5. Systeem & Status", "5. System i status" },
        ["nav.tab5"] = new[] { "6. Changelog", "6. Changelog", "6. Registro de cambios", "6. Journal des modifications", "6. Registro de alterações", "6. Değişiklik Günlüğü", "6. Changelog", "6. Dziennik zmian" },

        ["footer.ready"] = new[] { "Bereit", "Ready", "Listo", "Prêt", "Pronto", "Hazır", "Gereed", "Gotowe" },
        ["footer.defaults"] = new[] { "↺ Standardwerte", "↺ Defaults", "↺ Valores predeterminados", "↺ Valeurs par défaut", "↺ Padrões", "↺ Varsayılanlar", "↺ Standaardwaarden", "↺ Domyślne" },
        ["footer.close"] = new[] { "Schließen", "Close", "Cerrar", "Fermer", "Fechar", "Kapat", "Sluiten", "Zamknij" },
        ["footer.save"] = new[] { "💾 Speichern", "💾 Save", "💾 Guardar", "💾 Enregistrer", "💾 Salvar", "💾 Kaydet", "💾 Opslaan", "💾 Zapisz" },

        ["sub.general"] = new[] { "⚙️ Allgemein", "⚙️ General", "⚙️ General", "⚙️ Général", "⚙️ Geral", "⚙️ Genel", "⚙️ Algemeen", "⚙️ Ogólne" },
        ["sub.advanced"] = new[] { "🔧 Erweitert (Variablen)", "🔧 Advanced (Variables)", "🔧 Avanzado (Variables)", "🔧 Avancé (Variables)", "🔧 Avançado (Variáveis)", "🔧 Gelişmiş (Değişkenler)", "🔧 Geavanceerd (Variabelen)", "🔧 Zaawansowane (Zmienne)" },

        ["t1.providerCard"] = new[] { "🧠 AI-PROVIDER & MODELL", "🧠 AI PROVIDER & MODEL", "🧠 PROVEEDOR DE IA Y MODELO", "🧠 FOURNISSEUR IA & MODÈLE", "🧠 PROVEDOR DE IA E MODELO", "🧠 YAPAY ZEKA SAĞLAYICI & MODEL", "🧠 AI-PROVIDER & MODEL", "🧠 DOSTAWCA AI I MODEL" },
        ["t1.enableAi"] = new[] { "AI Chat (!ai) aktivieren", "Enable AI Chat (!ai)", "Activar AI Chat (!ai)", "Activer AI Chat (!ai)", "Ativar AI Chat (!ai)", "AI Chat (!ai) etkinleştir", "AI Chat (!ai) inschakelen", "Włącz AI Chat (!ai)" },
        ["t1.provider"] = new[] { "Provider", "Provider", "Proveedor", "Fournisseur", "Provedor", "Sağlayıcı", "Provider", "Dostawca" },
        ["t1.model"] = new[] { "Modell (leer = Provider-Standard)", "Model (empty = provider default)", "Modelo (vacío = predeterminado del proveedor)", "Modèle (vide = défaut du fournisseur)", "Modelo (vazio = padrão do provedor)", "Model (boş = sağlayıcı varsayılanı)", "Model (leeg = provider-standaard)", "Model (puste = domyślny dostawcy)" },
        ["t1.fallbackModel"] = new[] { "Fallback-Modell (optional bei Rate-Limit)", "Fallback model (optional on rate limit)", "Modelo de respaldo (opcional si hay límite)", "Modèle de secours (optionnel en cas de limite)", "Modelo reserva (opcional em limite de taxa)", "Yedek model (hız sınırında isteğe bağlı)", "Fallback-model (optioneel bij rate-limit)", "Model zapasowy (opcjonalny przy limicie)" },
        ["t1.apiUrl"] = new[] { "Custom API-URL (optional / Ollama / OpenAI-kompatibel)", "Custom API URL (optional / Ollama / OpenAI-compatible)", "URL de API personalizada (opcional / Ollama / compatible con OpenAI)", "URL d'API personnalisée (optionnel / Ollama / compatible OpenAI)", "URL de API personalizada (opcional / Ollama / compatível com OpenAI)", "Özel API URL (isteğe bağlı / Ollama / OpenAI uyumlu)", "Aangepaste API-URL (optioneel / Ollama / OpenAI-compatibel)", "Własny adres URL API (opcjonalny / Ollama / zgodny z OpenAI)" },
        ["t1.localHttp"] = new[] { "Lokales HTTP (localhost / Ollama) ohne HTTPS erlauben", "Allow local HTTP (localhost / Ollama) without HTTPS", "Permitir HTTP local (localhost / Ollama) sin HTTPS", "Autoriser HTTP local (localhost / Ollama) sans HTTPS", "Permitir HTTP local (localhost / Ollama) sem HTTPS", "HTTPS olmadan yerel HTTP (localhost / Ollama) izni", "Lokaal HTTP (localhost / Ollama) zonder HTTPS toestaan", "Zezwalaj na lokalne HTTP (localhost / Ollama) bez HTTPS" },
        ["t1.apiKeyHint"] = new[] { "🔑 API-Key (gespeichert in data\\api_key.txt — NICHT in settings.json!)", "🔑 API Key (stored in data\\api_key.txt — NOT in settings.json!)", "🔑 Clave API (guardada en data\\api_key.txt — ¡NO en settings.json!)", "🔑 Clé API (stockée dans data\\api_key.txt — PAS dans settings.json !)", "🔑 Chave API (salva em data\\api_key.txt — NÃO em settings.json!)", "🔑 API Anahtarı (data\\api_key.txt dosyasında — settings.json içinde DEĞİL!)", "🔑 API-sleutel (opgeslagen in data\\api_key.txt — NIET in settings.json!)", "🔑 Klucz API (zapisany w data\\api_key.txt — NIE w settings.json!)" },
        ["t1.saveKey"] = new[] { "💾 Key", "💾 Key", "💾 Clave", "💾 Clé", "💾 Chave", "💾 Anahtar", "💾 Sleutel", "💾 Klucz" },
        ["t1.promptCard"] = new[] { "💬 SYSTEM-PROMPT & PARAMETER", "💬 SYSTEM PROMPT & PARAMETERS", "💬 SYSTEM PROMPT Y PARÁMETROS", "💬 PROMPT SYSTÈME & PARAMÈTRES", "💬 PROMPT DE SISTEMA E PARÂMETROS", "💬 SİSTEM İSTEMİ & PARAMETRELER", "💬 SYSTEEMPROMPT & PARAMETERS", "💬 PROMPT SYSTEMOWY I PARAMETRY" },
        ["t1.promptHint"] = new[] { "System-Prompt (Persönlichkeit & Regeln für die KI)", "System Prompt (personality & rules for the AI)", "System Prompt (personalidad y reglas para la IA)", "Prompt système (personnalité & règles pour l'IA)", "Prompt de sistema (personalidade e regras da IA)", "Sistem İstemi (YZ için kişilik ve kurallar)", "Systeemprompt (persoonlijkheid & regels voor AI)", "Prompt systemowy (osobowość i zasady dla AI)" },
        ["t1.promptSearchTip"] = new[] { "Streamer.bot-Variable suchen (z. B. user, game, counter)...", "Search Streamer.bot variable (e.g. user, game, counter)...", "Buscar variable de Streamer.bot (p. ej. user, game, counter)...", "Rechercher une variable Streamer.bot (ex. user, game, counter)...", "Buscar variável do Streamer.bot (ex.: user, game, counter)...", "Streamer.bot değişkeni ara (örn. user, game, counter)...", "Zoek Streamer.bot-variabele (bijv. user, game, counter)...", "Szukaj zmiennej Streamer.bot (np. user, game, counter)..." },
        ["t1.varsBtn"] = new[] { "📌 Variablen", "📌 Variables", "📌 Variables", "📌 Variables", "📌 Variáveis", "📌 Değişkenler", "📌 Variabelen", "📌 Zmienne" },
        ["t1.insertBtn"] = new[] { "+ Einfügen", "+ Insert", "+ Insertar", "+ Insérer", "+ Inserir", "+ Ekle", "+ Invoegen", "+ Wstaw" },
        ["t1.varsListTip"] = new[] { "Doppelklick oder '+ Einfügen' fügt die Variable an der Cursor-Position ein", "Double-click or '+ Insert' inserts the variable at the cursor position", "Doble clic o '+ Insertar' inserta la variable en la posición del cursor", "Double-clic ou '+ Insérer' insère la variable à la position du curseur", "Clique duplo ou '+ Inserir' insere a variável na posição do cursor", "Çift tıklama veya '+ Ekle' değişkeni imleç konumuna ekler", "Dubbelklik of '+ Invoegen' voegt de variabele in bij de cursor", "Dwuklik lub '+ Wstaw' wstawia zmienną w pozycji kursora" },
        ["t1.placeholdersHint"] = new[] { "Platzhalter: %arg% (Argumente) · ~globalVar~ (Global) · %user:varName% (User-Variable)", "Placeholders: %arg% (Arguments) · ~globalVar~ (Global) · %user:varName% (User Variable)", "Marcadores: %arg% (Argumentos) · ~globalVar~ (Global) · %user:varName% (Variable de usuario)", "Variables : %arg% (Arguments) · ~globalVar~ (Global) · %user:varName% (Variable utilisateur)", "Marcadores: %arg% (Argumentos) · ~globalVar~ (Global) · %user:varName% (Variável de usuário)", "Yer tutucular: %arg% (Argümanlar) · ~globalVar~ (Global) · %user:varName% (Kullanıcı değişkeni)", "Plaatshouders: %arg% (Argumenten) · ~globalVar~ (Global) · %user:varName% (Gebruikersvariabele)", "Znaczniki: %arg% (Argumenty) · ~globalVar~ (Globalne) · %user:varName% (Zmienna użytkownika)" },
        ["t1.temp"] = new[] { "Temperatur (0.0–2.0)", "Temperature (0.0–2.0)", "Temperatura (0.0–2.0)", "Température (0.0–2.0)", "Temperatura (0.0–2.0)", "Sıcaklık (0.0–2.0)", "Temperatuur (0.0–2.0)", "Temperatura (0.0–2.0)" },
        ["t1.maxTokens"] = new[] { "Max. Tokens", "Max Tokens", "Máx. Tokens", "Max. Tokens", "Máx. Tokens", "Maks. Token", "Max. Tokens", "Maks. tokenów" },
        ["t1.thinking"] = new[] { "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)", "Gemini Thinking (-1=Auto)" },
        ["t1.timeout"] = new[] { "Timeout (5–60s)", "Timeout (5–60s)", "Tiempo límite (5–60s)", "Délai (5–60s)", "Timeout (5–60s)", "Zaman aşımı (5–60s)", "Time-out (5–60s)", "Limit czasu (5–60s)" },

        ["var.searchTip"] = new[] { "Nach Variablenname oder Beschreibung filtern", "Filter by variable name or description", "Filtrar por nombre o descripción", "Filtrer par nom ou description", "Filtrar por nome ou descrição", "Değişken adı veya açıklamaya göre filtrele", "Filter op variabelenaam of beschrijving", "Filtruj po nazwie lub opisie zmiennej" },
        ["var.reload"] = new[] { "🔄 Live laden", "🔄 Reload live", "🔄 Recargar en vivo", "🔄 Recharger", "🔄 Recarregar ao vivo", "🔄 Canlı yükle", "🔄 Live herladen", "🔄 Odśwież na żywo" },
        ["var.listTitle"] = new[] { "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)", "📋 VARIABLES GLOBALES DE STREAMER.BOT (VIVO)", "📋 VARIABLES GLOBALES STREAMER.BOT (LIVE)", "📋 VARIÁVEIS GLOBAIS DO STREAMER.BOT (AO VIVO)", "📋 STREAMER.BOT GLOBAL DEĞİŞKENLER (CANLI)", "📋 STREAMER.BOT GLOBALE VARIABELEN (LIVE)", "📋 ZMIENNE GLOBALNE STREAMER.BOT (NA ŻYWO)" },
        ["var.editTitle"] = new[] { "✏️ WERT KORRIGIEREN / LIVE SETZEN", "✏️ EDIT / SET LIVE VALUE", "✏️ EDITAR / APLICAR VALOR", "✏️ MODIFIER / APPLIQUER EN DIRECT", "✏️ EDITAR / DEFINIR VALOR AO VIVO", "✏️ DEĞERİ DÜZENLE / CANLI AYARLA", "✏️ WAARDE BEWERKEN / LIVE ZETTEN", "✏️ EDYTUJ / USTAW WARTOŚĆ NA ŻYWO" },
        ["var.selectHint"] = new[] { "Wähle links eine Variable aus.", "Select a variable on the left.", "Selecciona una variable a la izquierda.", "Sélectionnez une variable à gauche.", "Selecione uma variável à esquerda.", "Soldan bir değişken seçin.", "Selecteer links een variabele.", "Wybierz zmienną po lewej." },
        ["var.intLabel"] = new[] { "Ganzzahl-Wert:", "Integer value:", "Valor entero:", "Valeur entière :", "Valor inteiro:", "Tam sayı değeri:", "Geheel getal:", "Wartość całkowita:" },
        ["var.boolLabel"] = new[] { "Status (Boolean):", "Status (Boolean):", "Estado (Booleano):", "Statut (Booléen) :", "Status (Booleano):", "Durum (Boolean):", "Status (Boolean):", "Status (Boolean):" },
        ["var.strLabel"] = new[] { "Text-Wert:", "Text value:", "Valor de texto:", "Valeur texte :", "Valor de texto:", "Metin değeri:", "Tekstwaarde:", "Wartość tekstowa:" },
        ["var.apply"] = new[] { "✅ Live setzen", "✅ Set live", "✅ Aplicar en vivo", "✅ Appliquer", "✅ Definir ao vivo", "✅ Canlı uygula", "✅ Live instellen", "✅ Ustaw na żywo" },
        ["var.reset"] = new[] { "↺ Standard", "↺ Default", "↺ Predeterminado", "↺ Défaut", "↺ Padrão", "↺ Varsayılan", "↺ Standaard", "↺ Domyślna" },
        ["var.unsetTip"] = new[] { "Variable in Streamer.bot löschen (Unset)", "Delete variable in Streamer.bot (Unset)", "Eliminar variable en Streamer.bot (Unset)", "Supprimer la variable dans Streamer.bot (Unset)", "Excluir variável no Streamer.bot (Unset)", "Streamer.bot değişkenini sil (Unset)", "Variabele verwijderen in Streamer.bot (Unset)", "Usuń zmienną w Streamer.bot (Unset)" },
        ["var.customTitle"] = new[] { "➕ Freie Global-Variable setzen", "➕ Set custom global variable", "➕ Establecer variable global libre", "➕ Définir une variable globale libre", "➕ Definir variável global livre", "➕ Özel global değişken ayarla", "➕ Vrije globale variabele instellen", "➕ Ustaw własną zmienną globalną" },
        ["var.customSet"] = new[] { "Setzen", "Set", "Aplicar", "Définir", "Definir", "Ayarla", "Instellen", "Ustaw" },

        ["t2.guardCard"] = new[] { "🛡️ KOSTENSCHUTZ, COOLDOWNS & ROLLEN", "🛡️ COST GUARDRAILS, COOLDOWNS & ROLES", "🛡️ PROTECCIÓN DE COSTES, COOLDOWNS Y ROLES", "🛡️ PROTECTION DES COÛTS, COOLDOWNS & RÔLES", "🛡️ PROTEÇÃO DE CUSTOS, COOLDOWNS E FUNÇÕES", "🛡️ MALİYET KORUMASI, BEKLEME SÜRELERİ & ROLLER", "🛡️ KOSTENBESCHERMING, COOLDOWNS & ROLLEN", "🛡️ OCHRONA KOSZTÓW, COOLDOWNY I ROLE" },
        ["t2.roles"] = new[] { "Erlaubte Rollen", "Allowed roles", "Roles permitidos", "Rôles autorisés", "Funções permitidas", "İzin verilen roller", "Toegestane rollen", "Dozwolone role" },
        ["t2.dailyLimit"] = new[] { "Tageslimit Anfragen (0 = unbegrenzt)", "Daily request limit (0 = unlimited)", "Límite diario de peticiones (0 = ilimitado)", "Limite quotidienne (0 = illimité)", "Limite diário de pedidos (0 = ilimitado)", "Günlük istek limiti (0 = sınırsız)", "Daglimiet aanvragen (0 = onbeperkt)", "Dzienny limit zapytań (0 = bez limitu)" },
        ["t2.globalCd"] = new[] { "Globaler Cooldown (Sekunden)", "Global cooldown (seconds)", "Cooldown global (segundos)", "Cooldown global (secondes)", "Cooldown global (segundos)", "Global bekleme süresi (saniye)", "Globale cooldown (seconden)", "Globalny cooldown (sekundy)" },
        ["t2.userCd"] = new[] { "User-Cooldown (Sekunden)", "User cooldown (seconds)", "Cooldown por usuario (segundos)", "Cooldown utilisateur (secondes)", "Cooldown por usuário (segundos)", "Kullanıcı bekleme süresi (saniye)", "Gebruikerscooldown (seconden)", "Cooldown użytkownika (sekundy)" },
        ["t2.maxPrompt"] = new[] { "Max. Prompt-Länge (Zeichen)", "Max prompt length (characters)", "Longitud máx. del prompt (caracteres)", "Longueur max. du prompt (caractères)", "Tamanho máx. do prompt (caracteres)", "Maks. istem uzunluğu (karakter)", "Max. promptlengte (tekens)", "Maks. długość promptu (znaki)" },
        ["t2.modBypass"] = new[] { "Moderatoren & Broadcaster umgehen Cooldowns", "Moderators & Broadcaster bypass cooldowns", "Moderadores y Broadcaster omiten cooldowns", "Modérateurs & Broadcaster ignorent les cooldowns", "Moderadores e Broadcaster ignoram cooldowns", "Moderatörler ve Yayıncı bekleme süresini atlar", "Moderators & Broadcaster omzeilen cooldowns", "Moderatorzy i Broadcaster omijają cooldowny" },
        ["t2.memCard"] = new[] { "🧠 GEDÄCHTNIS & CHAT-AUSGABE", "🧠 MEMORY & CHAT OUTPUT", "🧠 MEMORIA Y SALIDA DE CHAT", "🧠 MÉMOIRE & SORTIE CHAT", "🧠 MEMÓRIA E SAÍDA DE CHAT", "🧠 BELLEK & SOHBET ÇIKTISI", "🧠 GEHEUGEN & CHATUITVOER", "🧠 PAMIĘĆ I WYJŚCIE CZATU" },
        ["t2.memMode"] = new[] { "Memory-Modus", "Memory mode", "Modo de memoria", "Mode mémoire", "Modo de memória", "Bellek modu", "Geheugenmodus", "Tryb pamięci" },
        ["t2.memTurns"] = new[] { "Gespeicherte Gesprächsrunden (Turns)", "Stored conversation turns", "Turnos de conversación guardados", "Tours de conversation enregistrés", "Turnos de conversa salvos", "Kaydedilen konuşma turu", "Opgeslagen gespreksrondes (Turns)", "Zapisane tury rozmowy (Turns)" },
        ["t2.maxChatMsgs"] = new[] { "Max. Chat-Nachrichten pro Antwort", "Max chat messages per reply", "Máx. mensajes de chat por respuesta", "Max. messages chat par réponse", "Máx. mensagens de chat por resposta", "Yanıt başına maks. sohbet mesajı", "Max. chatberichten per antwoord", "Maks. wiadomości czatu na odpowiedź" },
        ["t2.mentionUser"] = new[] { "User in Antwort erwähnen (@user)", "Mention user in reply (@user)", "Mencionar usuario en la respuesta (@user)", "Mentionner l'utilisateur dans la réponse (@user)", "Mencionar usuário na resposta (@user)", "Yanıtta kullanıcıdan bahset (@user)", "Gebruiker noemen in antwoord (@user)", "Wspomnij użytkownika w odpowiedzi (@user)" },
        ["t2.stripMd"] = new[] { "Markdown-Formatierung aus Antworten entfernen", "Strip Markdown formatting from replies", "Eliminar formato Markdown de las respuestas", "Supprimer le formatage Markdown des réponses", "Remover formatação Markdown das respostas", "Yanıtlardan Markdown biçimlendirmesini kaldır", "Markdown-opmaak uit antwoorden verwijderen", "Usuń formatowanie Markdown z odpowiedzi" },

        ["t3.activeLang"] = new[] { "🌐 Aktive Sprache:", "🌐 Active language:", "🌐 Idioma activo:", "🌐 Langue active :", "🌐 Idioma ativo:", "🌐 Aktif dil:", "🌐 Actieve taal:", "🌐 Aktywny język:" },
        ["t3.loadTemplate"] = new[] { "📋 Vorlage in Custom übernehmen", "📋 Copy template to Custom", "📋 Copiar plantilla a Custom", "📋 Copier le modèle vers Custom", "📋 Copiar modelo para Custom", "📋 Şablonu Custom'a kopyala", "📋 Sjabloon naar Custom kopiëren", "📋 Kopiuj szablon do Custom" },
        ["t3.resetTexts"] = new[] { "↺ Zurücksetzen", "↺ Reset", "↺ Restablecer", "↺ Réinitialiser", "↺ Redefinir", "↺ Sıfırla", "↺ Resetten", "↺ Resetuj" },

        ["t4.channelCard"] = new[] { "📡 UPDATE-KANAL & AUTOMATIK", "📡 UPDATE CHANNEL & AUTOMATION", "📡 CANAL DE ACTUALIZACIÓN Y AUTOMATIZACIÓN", "📡 CANAL DE MISE À JOUR & AUTOMATISATION", "📡 CANAL DE ATUALIZAÇÃO E AUTOMAÇÃO", "📡 GÜNCELLEME KANALI & OTOMASYON", "📡 UPDATEKANAAL & AUTOMATISERING", "📡 KANAŁ AKTUALIZACJI I AUTOMATYZACJA" },
        ["t4.stable"] = new[] { "📦 Stable (GitHub-Releases)", "📦 Stable (GitHub Releases)", "📦 Estable (GitHub Releases)", "📦 Stable (GitHub Releases)", "📦 Estável (GitHub Releases)", "📦 Kararlı (GitHub Sürümleri)", "📦 Stabiel (GitHub Releases)", "📦 Stabilny (Wydania GitHub)" },
        ["t4.stableDesc"] = new[] { "Stabile Releases von main.", "Stable releases from main.", "Versiones estables desde main.", "Versions stables depuis main.", "Versões estáveis da branch main.", "main dalından kararlı sürümler.", "Stabiele releases vanaf main.", "Stabilne wydania z gałęzi main." },
        ["t4.dev"] = new[] { "🧪 Dev / Beta (dev-Branch)", "🧪 Dev / Beta (dev branch)", "🧪 Dev / Beta (rama dev)", "🧪 Dev / Bêta (branche dev)", "🧪 Dev / Beta (branch dev)", "🧪 Dev / Beta (dev dalı)", "🧪 Dev / Bèta (dev-branch)", "🧪 Dev / Beta (gałąź dev)" },
        ["t4.devDesc"] = new[] { "Neueste Builds direkt vom dev-Branch.", "Latest builds directly from the dev branch.", "Últimas compilaciones directamente de la rama dev.", "Dernières versions directement depuis la branche dev.", "Builds mais recentes diretamente da branch dev.", "Doğrudan dev dalından en son derlemeler.", "Nieuwste builds direct van de dev-branch.", "Najnowsze kompilacje prosto z gałęzi dev." },
        ["t4.autoUpd"] = new[] { "Automatisch auf Updates prüfen (alle 24h)", "Automatically check for updates (every 24h)", "Buscar actualizaciones automáticamente (cada 24h)", "Vérifier les mises à jour automatiquement (24h)", "Verificar atualizações automaticamente (a cada 24h)", "Güncellemeleri otomatik kontrol et (her 24 saat)", "Automatisch controleren op updates (elke 24u)", "Automatycznie sprawdzaj aktualizacje (co 24h)" },
        ["t4.notifyChat"] = new[] { "Bei neuem Update im Twitch-Chat benachrichtigen", "Notify in Twitch chat when an update is available", "Notificar en el chat de Twitch si hay actualización", "Notifier dans le chat Twitch si mise à jour disponible", "Notificar no chat da Twitch quando houver atualização", "Yeni güncellemede Twitch sohbetinde bildir", "Melden in Twitch-chat bij nieuwe update", "Powiadamiaj na czacie Twitch o nowej aktualizacji" },
        ["t4.tokenCard"] = new[] { "🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)", "🔑 GITHUB TOKEN (OPTIONAL, DPAPI ENCRYPTED)", "🔑 TOKEN DE GITHUB (OPCIONAL, CIFRADO DPAPI)", "🔑 JETON GITHUB (OPTIONNEL, CHIFFRÉ DPAPI)", "🔑 TOKEN GITHUB (OPCIONAL, CRIPTOGRAFADO DPAPI)", "🔑 GITHUB TOKEN (İSTEĞE BAĞLI, DPAPI ŞİFRELİ)", "🔑 GITHUB-TOKEN (OPTIONEEL, DPAPI-VERSLEUTELD)", "🔑 TOKEN GITHUB (OPCJONALNY, SZYFROWANY DPAPI)" },
        ["t4.saveToken"] = new[] { "🔒 Token verschlüsselt speichern", "🔒 Save encrypted token", "🔒 Guardar token cifrado", "🔒 Enregistrer le jeton chiffré", "🔒 Salvar token criptografado", "🔒 Token'ı şifreli kaydet", "🔒 Token versleuteld opslaan", "🔒 Zapisz zaszyfrowany token" },
        ["t4.clearToken"] = new[] { "🗑️ Entfernen", "🗑️ Remove", "🗑️ Eliminar", "🗑️ Supprimer", "🗑️ Remover", "🗑️ Kaldır", "🗑️ Verwijderen", "🗑️ Usuń" },
        ["t4.ctrlCard"] = new[] { "🚀 UPDATE-STEUERUNG", "🚀 UPDATE CONTROLS", "🚀 CONTROL DE ACTUALIZACIONES", "🚀 CONTRÔLE DES MISES À JOUR", "🚀 CONTROLE DE ATUALIZAÇÕES", "🚀 GÜNCELLEME KONTROLÜ", "🚀 UPDATEBEHEER", "🚀 STEROWANIE AKTUALIZACJAMI" },
        ["t4.installedVer"] = new[] { "Installierte Version:", "Installed version:", "Versión instalada:", "Version installée :", "Versão instalada:", "Yüklü sürüm:", "Geïnstalleerde versie:", "Zainstalowana wersja:" },
        ["t4.checkUpd"] = new[] { "🔍 Jetzt auf Updates prüfen", "🔍 Check for updates now", "🔍 Buscar actualizaciones ahora", "🔍 Vérifier les mises à jour", "🔍 Verificar atualizações agora", "🔍 Şimdi güncellemeleri kontrol et", "🔍 Nu controleren op updates", "🔍 Sprawdź aktualizacje teraz" },
        ["t4.dlUpd"] = new[] { "⬇️ Update herunterladen (update.sb)", "⬇️ Download update (update.sb)", "⬇️ Descargar actualización (update.sb)", "⬇️ Télécharger la mise à jour (update.sb)", "⬇️ Baixar atualização (update.sb)", "⬇️ Güncellemeyi indir (update.sb)", "⬇️ Update downloaden (update.sb)", "⬇️ Pobierz aktualizację (update.sb)" },
        ["t4.rollback"] = new[] { "⏪ Rollback auf letztes Stable-Release", "⏪ Rollback to latest Stable release", "⏪ Volver a la última versión Stable", "⏪ Revenir à la dernière version Stable", "⏪ Reverter para a última versão Stable", "⏪ Son Kararlı sürüme geri dön", "⏪ Terugdraaien naar laatste Stable-release", "⏪ Przywróć ostatnie stabilne wydanie" },
        ["t4.openUpdDir"] = new[] { "📂 Update-Ordner öffnen", "📂 Open updates folder", "📂 Abrir carpeta de actualizaciones", "📂 Ouvrir le dossier des mises à jour", "📂 Abrir pasta de atualizações", "📂 Güncelleme klasörünü aç", "📂 Updatemap openen", "📂 Otwórz folder aktualizacji" },
        ["t4.pathHint"] = new[] { "Ablage: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Location: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Ubicación: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Emplacement : plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Local: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Konum: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Locatie: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb", "Lokalizacja: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\update.sb" },

        ["t5.liveCard"] = new[] { "📡 LIVE-STATUS & WARTUNG (1s AUTO-REFRESH)", "📡 LIVE STATUS & MAINTENANCE (1s AUTO-REFRESH)", "📡 ESTADO EN VIVO Y MANTENIMIENTO (1s)", "📡 STATUT EN DIRECT & MAINTENANCE (1s)", "📡 STATUS AO VIVO E MANUTENÇÃO (1s)", "📡 CANLI DURUM & BAKIM (1s OTOMATİK)", "📡 LIVE STATUS & ONDERHOUD (1s)", "📡 STATUS NA ŻYWO I KONSERWACJA (1s)" },
        ["t5.clearMem"] = new[] { "🧹 AI-Verlauf löschen", "🧹 Clear AI memory", "🧹 Borrar memoria de IA", "🧹 Effacer la mémoire IA", "🧹 Limpar memória da IA", "🧹 YZ belleğini temizle", "🧹 AI-geheugen wissen", "🧹 Wyczyść pamięć AI" },
        ["t5.resetDaily"] = new[] { "🔄 Tageslimit zurücksetzen", "🔄 Reset daily limit", "🔄 Reiniciar límite diario", "🔄 Réinitialiser limite quotidienne", "🔄 Zerar limite diário", "🔄 Günlük limiti sıfırla", "🔄 Daglimiet resetten", "🔄 Zresetuj limit dzienny" },
        ["t5.reloadSettings"] = new[] { "🔄 settings.json von Disk neu laden", "🔄 Reload settings.json from disk", "🔄 Recargar settings.json desde disco", "🔄 Recharger settings.json du disque", "🔄 Recarregar settings.json do disco", "🔄 settings.json diskten yeniden yükle", "🔄 settings.json herladen van schijf", "🔄 Przeładuj settings.json z dysku" },
        ["t5.openGithub"] = new[] { "🌐 GitHub-Repository öffnen", "🌐 Open GitHub repository", "🌐 Abrir repositorio de GitHub", "🌐 Ouvrir le dépôt GitHub", "🌐 Abrir repositório GitHub", "🌐 GitHub deposunu aç", "🌐 GitHub-repository openen", "🌐 Otwórz repozytorium GitHub" },
        ["t5.saveNote"] = new[] { "Hinweis: Änderungen werden nach Klick auf „Speichern“ sofort von allen laufenden Actions übernommen.", "Note: Changes take effect immediately for all running actions after clicking \"Save\".", "Nota: Los cambios se aplican inmediatamente a todas las acciones tras hacer clic en \"Guardar\".", "Remarque : Les modifications s'appliquent immédiatement après avoir cliqué sur « Enregistrer ».", "Nota: As alterações entram em vigor imediatamente após clicar em \"Salvar\".", "Not: Değişiklikler \"Kaydet\" tıklandıktan hemen sonra tüm çalışan aksiyonlarda geçerli olur.", "Opmerking: Wijzigingen worden direct toegepast nadat u op \"Opslaan\" klikt.", "Uwaga: Zmiany działają natychmiast po kliknięciu „Zapisz”." },
        ["t5.diagCard"] = new[] { "🛠️ DIAGNOSE, DEBUG & ABLAGE", "🛠️ DIAGNOSTICS, DEBUG & STORAGE", "🛠️ DIAGNÓSTICO, DEPURACIÓN Y ALMACENAMIENTO", "🛠️ DIAGNOSTIC, DÉBOGAGE & STOCKAGE", "🛠️ DIAGNÓSTICO, DEPURAÇÃO E ARMAZENAMENTO", "🛠️ TANILAMA, HATA AYIKLAMA & DEPOLAMA", "🛠️ DIAGNOSE, DEBUG & OPSLAG", "🛠️ DIAGNOSTYKA, DEBUG I PLIKI" },
        ["t5.debugChk"] = new[] { "Erweitertes Debug-Logging im Streamer.bot-Log aktivieren", "Enable extended debug logging in Streamer.bot log", "Activar registro de depuración extendido en Streamer.bot", "Activer la journalisation de débogage étendue dans Streamer.bot", "Ativar log de depuração estendido no Streamer.bot", "Streamer.bot günlüğünde gelişmiş hata ayıklamayı etkinleştir", "Uitgebreide debug-logging in Streamer.bot-log inschakelen", "Włącz rozszerzone logowanie debugowania w Streamer.bot" },
        ["t5.storageInfo"] = new[] { "💾 Einheitliche Plugin-Ablagestruktur:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Auto-Backups: plugins\\sbot_ai_chat\\data\\backups\\ (letzte 10)\n• AI API-Key: plugins\\sbot_ai_chat\\data\\api_key.txt\n• GitHub Token: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Updates: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Unified plugin storage layout:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Auto-backups: plugins\\sbot_ai_chat\\data\\backups\\ (last 10)\n• AI API key: plugins\\sbot_ai_chat\\data\\api_key.txt\n• GitHub token: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Updates: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Estructura unificada del plugin:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Copias de seguridad: plugins\\sbot_ai_chat\\data\\backups\\ (últimas 10)\n• Clave API IA: plugins\\sbot_ai_chat\\data\\api_key.txt\n• Token GitHub: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Actualizaciones: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Structure unifiée du plugin :\n• settings.json : plugins\\sbot_ai_chat\\data\\settings.json\n• Sauvegardes auto : plugins\\sbot_ai_chat\\data\\backups\\ (10 dernières)\n• Clé API IA : plugins\\sbot_ai_chat\\data\\api_key.txt\n• Jeton GitHub : plugins\\sbot_ai_chat\\data\\github_token.txt\n• Mises à jour : plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Estrutura unificada do plugin:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Backups automáticos: plugins\\sbot_ai_chat\\data\\backups\\ (últimos 10)\n• Chave API IA: plugins\\sbot_ai_chat\\data\\api_key.txt\n• Token GitHub: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Atualizações: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Birleşik eklenti depolama yapısı:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Otomatik yedekler: plugins\\sbot_ai_chat\\data\\backups\\ (son 10)\n• YZ API anahtarı: plugins\\sbot_ai_chat\\data\\api_key.txt\n• GitHub token: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Güncellemeler: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Uniforme plugin-opslagstructuur:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Auto-back-ups: plugins\\sbot_ai_chat\\data\\backups\\ (laatste 10)\n• AI API-sleutel: plugins\\sbot_ai_chat\\data\\api_key.txt\n• GitHub-token: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Updates: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\", "💾 Jednolita struktura plików wtyczki:\n• settings.json: plugins\\sbot_ai_chat\\data\\settings.json\n• Kopie zapasowe: plugins\\sbot_ai_chat\\data\\backups\\ (ostatnie 10)\n• Klucz API AI: plugins\\sbot_ai_chat\\data\\api_key.txt\n• Token GitHub: plugins\\sbot_ai_chat\\data\\github_token.txt\n• Aktualizacje: plugins\\sbot_ai_chat\\updates\\<ver|dev-sha>\\" },
        ["t5.openPluginDir"] = new[] { "📂 Plugin-Ordner", "📂 Plugin folder", "📂 Carpeta del plugin", "📂 Dossier du plugin", "📂 Pasta do plugin", "📂 Eklenti klasörü", "📂 Pluginmap", "📂 Folder wtyczki" },
        ["t5.openDataDir"] = new[] { "📁 Data-Ordner", "📁 Data folder", "📁 Carpeta Data", "📁 Dossier Data", "📁 Pasta Data", "📁 Veri klasörü", "📁 Datamap", "📁 Folder Data" },
        ["t5.openBackupsDir"] = new[] { "🗂️ Backups-Ordner", "🗂️ Backups folder", "🗂️ Carpeta Backups", "🗂️ Dossier Backups", "🗂️ Pasta Backups", "🗂️ Yedekler klasörü", "🗂️ Back-upmap", "🗂️ Folder kopii" },
        ["t5.migrateLegacy"] = new[] { "📋 Legacy-Migration", "📋 Legacy migration", "📋 Migración Legacy", "📋 Migration Legacy", "📋 Migração Legacy", "📋 Eski veri aktarımı", "📋 Legacy-migratie", "📋 Migracja Legacy" },

        ["t6.devCommits"] = new[] { "🧪 Dev-Commits", "🧪 Dev Commits", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Commits Dev", "🧪 Dev Commit'leri", "🧪 Dev-commits", "🧪 Commity Dev" },
        ["t6.releases"] = new[] { "📦 Releases", "📦 Releases", "📦 Lanzamientos", "📦 Versions", "📦 Releases", "📦 Sürümler", "📦 Releases", "📦 Wydania" },
        ["t6.refresh"] = new[] { "🔄 Aktualisieren", "🔄 Refresh", "🔄 Actualizar", "🔄 Actualiser", "🔄 Atualizar", "🔄 Yenile", "🔄 Vernieuwen", "🔄 Odśwież" },
        ["t6.clickRefresh"] = new[] { "Klicke auf Aktualisieren...", "Click Refresh...", "Haz clic en Actualizar...", "Cliquez sur Actualiser...", "Clique em Atualizar...", "Yenile'ye tıklayın...", "Klik op Vernieuwen...", "Kliknij Odśwież..." },

        ["status.saved"] = new[] { "✅ Gespeichert (+ Backup)  •  {0}", "✅ Saved (+ backup)  •  {0}", "✅ Guardado (+ copia)  •  {0}", "✅ Enregistré (+ sauvegarde)  •  {0}", "✅ Salvo (+ backup)  •  {0}", "✅ Kaydedildi (+ yedek)  •  {0}", "✅ Opgeslagen (+ back-up)  •  {0}", "✅ Zapisano (+ kopia)  •  {0}" },
        ["status.saveError"] = new[] { "❌ Fehler beim Speichern von settings.json.", "❌ Failed to save settings.json.", "❌ Error al guardar settings.json.", "❌ Échec de l'enregistrement de settings.json.", "❌ Erro ao salvar settings.json.", "❌ settings.json kaydedilemedi.", "❌ Fout bij opslaan van settings.json.", "❌ Błąd zapisu settings.json." },
        ["status.defaultsLoaded"] = new[] { "↺ Standardwerte geladen (noch nicht gespeichert).", "↺ Defaults loaded (not saved yet).", "↺ Valores predeterminados cargados (sin guardar).", "↺ Valeurs par défaut chargées (non enregistrées).", "↺ Padrões carregados (ainda não salvo).", "↺ Varsayılanlar yüklendi (henüz kaydedilmedi).", "↺ Standaardwaarden geladen (nog niet opgeslagen).", "↺ Załadowano domyślne (jeszcze nie zapisano)." },
        ["status.templateCopied"] = new[] { "📋 Vorlage ({0}) in Custom übernommen.", "📋 Template ({0}) copied to Custom.", "📋 Plantilla ({0}) copiada a Custom.", "📋 Modèle ({0}) copié dans Custom.", "📋 Modelo ({0}) copiado para Custom.", "📋 Şablon ({0}) Custom'a kopyalandı.", "📋 Sjabloon ({0}) gekopieerd naar Custom.", "📋 Szablon ({0}) skopiowany do Custom." },
        ["status.textsReset"] = new[] { "↺ Eigene Texte zurückgesetzt.", "↺ Custom texts reset.", "↺ Textos personalizados restablecidos.", "↺ Textes personnalisés réinitialisés.", "↺ Textos personalizados redefinidos.", "↺ Özel metinler sıfırlandı.", "↺ Eigen teksten gereset.", "↺ Własne teksty zresetowane." },
        ["dialog.defaultsTitle"] = new[] { "Standardwerte", "Defaults", "Valores predeterminados", "Valeurs par défaut", "Padrões", "Varsayılanlar", "Standaardwaarden", "Domyślne" },
        ["dialog.defaultsPrompt"] = new[] { "Alle Einstellungen auf Standardwerte zurücksetzen?", "Reset all settings to default values?", "¿Restablecer todos los ajustes a sus valores predeterminados?", "Réinitialiser tous les paramètres par défaut ?", "Redefinir todas as configurações para os valores padrão?", "Tüm ayarlar varsayılan değerlere sıfırlansın mı?", "Alle instellingen terugzetten naar standaardwaarden?", "Przywrócić wszystkie ustawienia do wartości domyślnych?" },
        ["dialog.saveErrorTitle"] = new[] { "Speicherfehler", "Save Error", "Error al guardar", "Erreur d'enregistrement", "Erro ao salvar", "Kaydetme Hatası", "Opslagfout", "Błąd zapisu" }
    };

    private string UiText(string key, string guiLang)
    {
        string[] arr;
        if (GuiTexts.TryGetValue(key, out arr) && arr != null && arr.Length >= 8)
        {
            int idx = GetGuiLangIndex(guiLang);
            if (idx >= 0 && idx < arr.Length && !string.IsNullOrEmpty(arr[idx])) return arr[idx];
            if (!string.IsNullOrEmpty(arr[1])) return arr[1];
        }
        return key;
    }

    private string UiTextFmt(string key, string guiLang, params object[] fmtArgs)
    {
        string tpl = UiText(key, guiLang);
        try { return string.Format(CultureInfo.InvariantCulture, tpl, fmtArgs); }
        catch { return tpl; }
    }

    private void ApplyGuiLanguageToTree(DependencyObject root, string guiLang)
    {
        if (root == null) return;
        FrameworkElement fe = root as FrameworkElement;
        if (fe != null && fe.Tag is string)
        {
            string tag = (string)fe.Tag;
            string[] parts = tag.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.StartsWith("i18n:", StringComparison.OrdinalIgnoreCase))
                {
                    string key = part.Substring(5).Trim();
                    string val = UiText(key, guiLang);
                    TextBlock tb = fe as TextBlock;
                    if (tb != null) tb.Text = val;
                    else
                    {
                        ContentControl cc = fe as ContentControl;
                        if (cc != null) cc.Content = val;
                    }
                }
                else if (part.StartsWith("tip:", StringComparison.OrdinalIgnoreCase))
                {
                    string tipKey = part.Substring(4).Trim();
                    fe.ToolTip = UiText(tipKey, guiLang);
                }
            }
        }
        try
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                DependencyObject depChild = child as DependencyObject;
                if (depChild != null) ApplyGuiLanguageToTree(depChild, guiLang);
            }
        }
        catch { }
    }

    private string GetLanguage()
    {
        string argLang = GetArgString("aiChatLanguage");
        if (!string.IsNullOrEmpty(argLang))
        {
            string normalizedArg = NormalizeLanguage(argLang);
            SetVar(VarLanguage, normalizedArg);
            return normalizedArg;
        }
        return GetStoredLanguageFast();
    }

    private string GetStoredLanguageFast()
    {
        if (HasSettingsFile())
        {
            AiPluginSettings js = LoadSettingsFromDiskCached();
            if (js != null && !string.IsNullOrWhiteSpace(js.Language))
                return NormalizeLanguage(js.Language);
        }
        string globalLang = GetGlobalStringRaw(VarLanguage);
        return !string.IsNullOrWhiteSpace(globalLang) ? NormalizeLanguage(globalLang) : DetectSystemLanguage();
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return DetectSystemLanguage();
        string s = raw.Trim().ToLowerInvariant().Replace("_", "-");
        switch (s)
        {
            case "custom": case "eigen": case "benutzerdefiniert": return "custom";
            case "de": case "german": case "deutsch": case "deu": return "de";
            case "en": case "english": case "eng": return "en";
            case "es": case "spanish": case "espanol": case "español": case "esp": return "es";
            case "fr": case "french": case "francais": case "français": case "fra": return "fr";
            case "pt": case "pt-br": case "ptbr": case "portuguese": case "portugues": case "português": case "por": return "pt-br";
            case "tr": case "turkish": case "turkce": case "türkçe": case "tur": return "tr";
            case "nl": case "dutch": case "nederlands": case "nld": return "nl";
            case "pl": case "polish": case "polski": case "pol": return "pl";
            default: return "en";
        }
    }

    private string Msg(string key, string lang)
    {
        string normalized = NormalizeLanguage(lang);
        if (normalized == "custom")
        {
            string argVal = GetArgStringRaw(key);
            if (!string.IsNullOrEmpty(argVal))
            {
                SetVar(GlobalPrefix + key, argVal);
                return argVal;
            }

            if (HasSettingsFile())
            {
                AiPluginSettings js = LoadSettingsFromDiskCached();
                string jsonVal;
                if (js != null && js.CustomMessages != null && js.CustomMessages.TryGetValue(key, out jsonVal) && !string.IsNullOrEmpty(jsonVal))
                    return jsonVal;
            }
            else
            {
                string savedVal = GetGlobalStringPreserveSpaces(GlobalPrefix + key);
                if (!string.IsNullOrEmpty(savedVal))
                    return savedVal;
            }

            return GetBuiltInMessage(key, "en");
        }
        return GetBuiltInMessage(key, normalized);
    }

    private string[] GetAllMessageKeys()
    {
        return new string[]
        {
            "aiChatMsgUsage",
            "aiChatMsgDisabled",
            "aiChatMsgRoleDenied",
            "aiChatMsgPromptTooLong",
            "aiChatMsgBusy",
            "aiChatMsgGlobalCooldown",
            "aiChatMsgUserCooldown",
            "aiChatMsgDailyLimitReached",
            "aiChatMsgMissingApiKey",
            "aiChatMsgApiError",
            "aiChatMsgRateLimited",
            "aiChatMsgEmptyResponse",
            "aiChatMsgEnabledSet",
            "aiChatMsgDisabledSet",
            "aiChatMsgMemoryCleared",
            "aiChatMsgDailyLimitReset",
            "aiChatMsgStats",
            "aiChatMsgPermissionDenied",
            "aiChatMsgUpdateAvailable",
            "aiChatMsgUpdateUpToDate",
            "aiChatMsgUpdateCheckFailed",
            "aiChatMsgUpdateDenied",
            "aiChatMsgUpdateDownloadSuccess",
            "aiChatMsgUpdateDownloadFileOnly",
            "aiChatMsgUpdateDownloadFailed",
            "aiChatMsgUpdateDownloadDenied"
        };
    }

    private string GetBuiltInMessage(string key, string lang)
    {
        switch (lang)
        {
            case "en": return GetMessagesEn(key);
            case "es": return GetMessagesEs(key);
            case "fr": return GetMessagesFr(key);
            case "pt-br": return GetMessagesPtBr(key);
            case "tr": return GetMessagesTr(key);
            case "nl": return GetMessagesNl(key);
            case "pl": return GetMessagesPl(key);
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesDe(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Nutzung: !ai <Deine Frage> (z. B. !ai Erkläre mir Schwarze Löcher in einem Satz)";
            case "aiChatMsgDisabled": return "⏸️ Der AI-Chat ist aktuell deaktiviert.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai ist aktuell nur für %role% freigeschaltet.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, deine Frage ist zu lang (max. %max% Zeichen).";
            case "aiChatMsgBusy": return "⏳ %user%, ich beantworte gerade noch eine andere Frage. Versuch es gleich nochmal!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, der AI-Chat hat noch %seconds%s Cooldown.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, bitte warte noch %seconds%s bis zu deiner nächsten Frage.";
            case "aiChatMsgDailyLimitReached": return "🛑 Das tägliche AI-Anfragelimit (%limit%) wurde erreicht (Kostenschutz). Morgen geht es weiter!";
            case "aiChatMsgMissingApiKey": return "⚠️ AI-Chat ist noch nicht konfiguriert (API-Key fehlt). Details im Streamer.bot-Log.";
            case "aiChatMsgApiError": return "⚠️ %user%, die AI konnte gerade nicht antworten. Details im Streamer.bot-Log.";
            case "aiChatMsgRateLimited": return "🚦 %user%, der AI-Anbieter meldet gerade ein Rate-Limit oder aufgebrauchtes Kontingent. Bitte später erneut versuchen.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, die AI hat keine verwertbare Antwort geliefert.";
            case "aiChatMsgEnabledSet": return "✅ AI-Chat (!ai) wurde aktiviert.";
            case "aiChatMsgDisabledSet": return "⏸️ AI-Chat (!ai) wurde deaktiviert.";
            case "aiChatMsgMemoryCleared": return "🧹 Der AI-Gesprächsverlauf wurde zurückgesetzt.";
            case "aiChatMsgDailyLimitReset": return "🔄 Der tägliche AI-Anfragezähler wurde zurückgesetzt.";
            case "aiChatMsgStats": return "🤖 AI-Chat v%version% | Status: %status% | %provider% (%model%) | Heute: %dailyRequests%/%dailyLimit% Anfragen (%dailyTokens% Tokens) | Gesamt: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, du hast keine Berechtigung für diesen Befehl! (Nur Moderatoren/Broadcaster)";
            case "aiChatMsgUpdateAvailable": return "🔔 AI-Chat-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI-Chat ist auf dem neuesten Stand (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, nur der Broadcaster darf den Update-Check ausführen!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, nur der Broadcaster darf das Update herunterladen!";
            default: return "";
        }
    }

    private string GetMessagesEn(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Usage: !ai <Your question> (e.g. !ai Explain black holes in one sentence)";
            case "aiChatMsgDisabled": return "⏸️ AI Chat is currently disabled.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai is currently restricted to %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, your prompt is too long (max %max% characters).";
            case "aiChatMsgBusy": return "⏳ %user%, I'm still answering another question. Please try again in a moment!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, AI Chat is on cooldown for %seconds%s.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, please wait %seconds%s before asking again.";
            case "aiChatMsgDailyLimitReached": return "🛑 The daily AI request limit (%limit%) has been reached (cost protection). Try again tomorrow!";
            case "aiChatMsgMissingApiKey": return "⚠️ AI Chat is not configured yet (missing API key). Check Streamer.bot logs for details.";
            case "aiChatMsgApiError": return "⚠️ %user%, the AI could not respond right now. Check Streamer.bot logs for details.";
            case "aiChatMsgRateLimited": return "🚦 %user%, the AI provider is currently rate-limited or out of quota. Please try again later.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, the AI did not return a usable response.";
            case "aiChatMsgEnabledSet": return "✅ AI Chat (!ai) has been enabled.";
            case "aiChatMsgDisabledSet": return "⏸️ AI Chat (!ai) has been disabled.";
            case "aiChatMsgMemoryCleared": return "🧹 AI conversation memory has been cleared.";
            case "aiChatMsgDailyLimitReset": return "🔄 Daily AI request counter has been reset.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Status: %status% | %provider% (%model%) | Today: %dailyRequests%/%dailyLimit% reqs (%dailyTokens% tokens) | Total: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, you don't have permission to use this command! (Moderators/Broadcaster only)";
            case "aiChatMsgUpdateAvailable": return "🔔 AI Chat update available! Current: v%currentVersion% → Latest: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat is up to date (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Update check failed (current: v%currentVersion%). Check Streamer.bot logs for details.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, only the broadcaster can run the update check!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% saved (%filePath%) & copied to clipboard! In Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% saved to: %filePath% (copy contents → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Failed to download update v%latestVersion%. Check Streamer.bot logs for details.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, only the broadcaster can download updates!";
            default: return GetMessagesDe(key);
        }
    }

    private string GetMessagesEs(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Uso: !ai <Tu pregunta> (ej. !ai Explícame los agujeros negros en una frase)";
            case "aiChatMsgDisabled": return "⏸️ El chat de IA está desactivado actualmente.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai está restringido actualmente a %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, tu pregunta es demasiado larga (máx. %max% caracteres).";
            case "aiChatMsgBusy": return "⏳ %user%, todavía estoy respondiendo otra pregunta. ¡Inténtalo de nuevo en un momento!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, el chat de IA tiene %seconds%s de enfriamiento.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, espera %seconds%s antes de volver a preguntar.";
            case "aiChatMsgDailyLimitReached": return "🛑 Se alcanzó el límite diario de solicitudes de IA (%limit%) (protección de costos). ¡Vuelve mañana!";
            case "aiChatMsgMissingApiKey": return "⚠️ El chat de IA aún no está configurado (falta la clave API). Revisa el registro de Streamer.bot.";
            case "aiChatMsgApiError": return "⚠️ %user%, la IA no pudo responder en este momento. Revisa el registro de Streamer.bot.";
            case "aiChatMsgRateLimited": return "🚦 %user%, el proveedor de IA alcanzó el límite de velocidad o cuota. Inténtalo más tarde.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, la IA no devolvió una respuesta útil.";
            case "aiChatMsgEnabledSet": return "✅ El chat de IA (!ai) ha sido activado.";
            case "aiChatMsgDisabledSet": return "⏸️ El chat de IA (!ai) ha sido desactivado.";
            case "aiChatMsgMemoryCleared": return "🧹 Se borró el historial de conversación de la IA.";
            case "aiChatMsgDailyLimitReset": return "🔄 Se reinició el contador diario de solicitudes de IA.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Estado: %status% | %provider% (%model%) | Hoy: %dailyRequests%/%dailyLimit% (%dailyTokens% tokens) | Total: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, no tienes permiso para usar este comando. (Solo Moderadores/Broadcaster)";
            case "aiChatMsgUpdateAvailable": return "🔔 ¡Actualización de AI Chat disponible! Actual: v%currentVersion% → Nueva: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat está actualizado (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Error al comprobar actualizaciones (actual: v%currentVersion%). Revisa el registro de Streamer.bot.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, ¡solo el broadcaster puede comprobar actualizaciones!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 ¡Actualización v%latestVersion% guardada (%filePath%) y copiada al portapapeles! En Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Actualización v%latestVersion% guardada en: %filePath% (copia el contenido → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Error al descargar la actualización v%latestVersion%. Revisa el registro de Streamer.bot.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, ¡solo el broadcaster puede descargar actualizaciones!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesFr(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Utilisation : !ai <Votre question> (ex. !ai Explique les trous noirs en une phrase)";
            case "aiChatMsgDisabled": return "⏸️ Le chat IA est actuellement désactivé.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai est actuellement réservé à : %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, votre question est trop longue (max %max% caractères).";
            case "aiChatMsgBusy": return "⏳ %user%, je réponds encore à une autre question. Réessayez dans un instant !";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, le chat IA est en recharge pour encore %seconds%s.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, veuillez patienter %seconds%s avant de reposer une question.";
            case "aiChatMsgDailyLimitReached": return "🛑 La limite quotidienne de requêtes IA (%limit%) est atteinte (protection des coûts). À demain !";
            case "aiChatMsgMissingApiKey": return "⚠️ Le chat IA n'est pas encore configuré (clé API manquante). Voir les logs Streamer.bot.";
            case "aiChatMsgApiError": return "⚠️ %user%, l'IA n'a pas pu répondre pour le moment. Voir les logs Streamer.bot.";
            case "aiChatMsgRateLimited": return "🚦 %user%, le fournisseur IA signale une limite de débit ou de quota. Réessayez plus tard.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, l'IA n'a pas renvoyé de réponse exploitable.";
            case "aiChatMsgEnabledSet": return "✅ Le chat IA (!ai) a été activé.";
            case "aiChatMsgDisabledSet": return "⏸️ Le chat IA (!ai) a été désactivé.";
            case "aiChatMsgMemoryCleared": return "🧹 L'historique de conversation de l'IA a été réinitialisé.";
            case "aiChatMsgDailyLimitReset": return "🔄 Le compteur quotidien de requêtes IA a été réinitialisé.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Statut : %status% | %provider% (%model%) | Aujourd'hui : %dailyRequests%/%dailyLimit% (%dailyTokens% tokens) | Total : %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, vous n'avez pas la permission d'utiliser cette commande ! (Modérateurs/Broadcaster uniquement)";
            case "aiChatMsgUpdateAvailable": return "🔔 Mise à jour AI Chat disponible ! Actuelle : v%currentVersion% → Nouvelle : v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat est à jour (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Échec de la vérification de mise à jour (actuelle : v%currentVersion%). Voir les logs Streamer.bot.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, seul le broadcaster peut vérifier les mises à jour !";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Mise à jour v%latestVersion% enregistrée (%filePath%) et copiée dans le presse-papiers ! Streamer.bot : Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Mise à jour v%latestVersion% enregistrée dans : %filePath% (copiez le contenu → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Échec du téléchargement de la mise à jour v%latestVersion%. Voir les logs Streamer.bot.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, seul le broadcaster peut télécharger les mises à jour !";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPtBr(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Uso: !ai <Sua pergunta> (ex.: !ai Explique buracos negros em uma frase)";
            case "aiChatMsgDisabled": return "⏸️ O chat de IA está desativado no momento.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai está restrito no momento a %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, sua pergunta é muito longa (máx. %max% caracteres).";
            case "aiChatMsgBusy": return "⏳ %user%, ainda estou respondendo outra pergunta. Tente novamente em instantes!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, o chat de IA está em recarga por %seconds%s.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, aguarde %seconds%s antes de perguntar novamente.";
            case "aiChatMsgDailyLimitReached": return "🛑 O limite diário de solicitações de IA (%limit%) foi atingido (proteção de custos). Volte amanhã!";
            case "aiChatMsgMissingApiKey": return "⚠️ O chat de IA ainda não foi configurado (chave API ausente). Veja os logs do Streamer.bot.";
            case "aiChatMsgApiError": return "⚠️ %user%, a IA não conseguiu responder agora. Veja os logs do Streamer.bot.";
            case "aiChatMsgRateLimited": return "🚦 %user%, o provedor de IA atingiu o limite de taxa ou cota. Tente novamente mais tarde.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, a IA não retornou uma resposta válida.";
            case "aiChatMsgEnabledSet": return "✅ Chat de IA (!ai) ativado.";
            case "aiChatMsgDisabledSet": return "⏸️ Chat de IA (!ai) desativado.";
            case "aiChatMsgMemoryCleared": return "🧹 O histórico de conversa da IA foi limpo.";
            case "aiChatMsgDailyLimitReset": return "🔄 O contador diário de solicitações de IA foi zerado.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Status: %status% | %provider% (%model%) | Hoje: %dailyRequests%/%dailyLimit% (%dailyTokens% tokens) | Total: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, você não tem permissão para usar este comando! (Apenas Moderadores/Broadcaster)";
            case "aiChatMsgUpdateAvailable": return "🔔 Atualização de AI Chat disponível! Atual: v%currentVersion% → Nova: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat está atualizado (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Falha ao verificar atualizações (atual: v%currentVersion%). Veja os logs do Streamer.bot.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, apenas o broadcaster pode verificar atualizações!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Atualização v%latestVersion% salva (%filePath%) e copiada para a área de transferência! Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Atualização v%latestVersion% salva em: %filePath% (copie o conteúdo → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Falha ao baixar a atualização v%latestVersion%. Veja os logs do Streamer.bot.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, apenas o broadcaster pode baixar atualizações!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesTr(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Kullanım: !ai <Sorunuz> (örn. !ai Kara delikleri tek cümlede açıkla)";
            case "aiChatMsgDisabled": return "⏸️ Yapay zeka sohbeti şu anda devre dışı.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai şu anda sadece %role% için açık.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, sorunuz çok uzun (en fazla %max% karakter).";
            case "aiChatMsgBusy": return "⏳ %user%, şu anda başka bir soruyu yanıtlıyorum. Biraz sonra tekrar deneyin!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, yapay zeka sohbeti için %seconds%sn bekleme süresi var.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, tekrar sormadan önce %seconds%sn bekleyin.";
            case "aiChatMsgDailyLimitReached": return "🛑 Günlük yapay zeka istek sınırına (%limit%) ulaşıldı (maliyet koruması). Yarın tekrar deneyin!";
            case "aiChatMsgMissingApiKey": return "⚠️ Yapay zeka sohbeti henüz yapılandırılmadı (API anahtarı eksik). Streamer.bot loglarını kontrol edin.";
            case "aiChatMsgApiError": return "⚠️ %user%, yapay zeka şu anda yanıt veremedi. Streamer.bot loglarını kontrol edin.";
            case "aiChatMsgRateLimited": return "🚦 %user%, yapay zeka sağlayıcısı hız veya kota sınırına ulaştı. Daha sonra tekrar deneyin.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, yapay zeka kullanılabilir bir yanıt döndürmedi.";
            case "aiChatMsgEnabledSet": return "✅ Yapay zeka sohbeti (!ai) etkinleştirildi.";
            case "aiChatMsgDisabledSet": return "⏸️ Yapay zeka sohbeti (!ai) devre dışı bırakıldı.";
            case "aiChatMsgMemoryCleared": return "🧹 Yapay zeka konuşma geçmişi temizlendi.";
            case "aiChatMsgDailyLimitReset": return "🔄 Günlük yapay zeka istek sayacı sıfırlandı.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Durum: %status% | %provider% (%model%) | Bugün: %dailyRequests%/%dailyLimit% (%dailyTokens% token) | Toplam: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, bu komutu kullanma yetkiniz yok! (Sadece Moderatörler/Yayıncı)";
            case "aiChatMsgUpdateAvailable": return "🔔 AI Chat güncellemesi mevcut! Mevcut: v%currentVersion% → Yeni: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat güncel (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Güncelleme kontrolü başarısız (mevcut: v%currentVersion%). Streamer.bot loglarını kontrol edin.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, güncelleme kontrolünü sadece yayıncı yapabilir!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 v%latestVersion% güncellemesi kaydedildi (%filePath%) ve panoya kopyalandı! Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 v%latestVersion% güncellemesi şuraya kaydedildi: %filePath% (içeriği kopyala → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ v%latestVersion% güncellemesi indirilemedi. Streamer.bot loglarını kontrol edin.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, güncellemeleri sadece yayıncı indirebilir!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesNl(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Gebruik: !ai <Je vraag> (bijv. !ai Leg zwarte gaten uit in één zin)";
            case "aiChatMsgDisabled": return "⏸️ AI Chat is momenteel uitgeschakeld.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai is momenteel beperkt tot %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, je vraag is te lang (max. %max% tekens).";
            case "aiChatMsgBusy": return "⏳ %user%, ik beantwoord nog een andere vraag. Probeer het zo nog eens!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, AI Chat heeft nog %seconds%s cooldown.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, wacht nog %seconds%s voor je volgende vraag.";
            case "aiChatMsgDailyLimitReached": return "🛑 De dagelijkse AI-limiet (%limit%) is bereikt (kostenbescherming). Morgen weer!";
            case "aiChatMsgMissingApiKey": return "⚠️ AI Chat is nog niet ingesteld (API-sleutel ontbreekt). Controleer de Streamer.bot-logs.";
            case "aiChatMsgApiError": return "⚠️ %user%, de AI kon nu niet antwoorden. Controleer de Streamer.bot-logs.";
            case "aiChatMsgRateLimited": return "🚦 %user%, de AI-provider meldt een rate-limit of quotumlimiet. Probeer het later opnieuw.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, de AI gaf geen bruikbaar antwoord terug.";
            case "aiChatMsgEnabledSet": return "✅ AI Chat (!ai) is ingeschakeld.";
            case "aiChatMsgDisabledSet": return "⏸️ AI Chat (!ai) is uitgeschakeld.";
            case "aiChatMsgMemoryCleared": return "🧹 De AI-gespreksgeschiedenis is gewist.";
            case "aiChatMsgDailyLimitReset": return "🔄 De dagelijkse AI-teller is gereset.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Status: %status% | %provider% (%model%) | Vandaag: %dailyRequests%/%dailyLimit% (%dailyTokens% tokens) | Totaal: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, je hebt geen rechten voor dit commando! (Alleen Moderators/Broadcaster)";
            case "aiChatMsgUpdateAvailable": return "🔔 AI Chat-update beschikbaar! Huidig: v%currentVersion% → Nieuw: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat is up-to-date (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Update-controle mislukt (huidig: v%currentVersion%). Controleer de Streamer.bot-logs.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, alleen de broadcaster mag op updates controleren!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Update v%latestVersion% opgeslagen (%filePath%) & naar klembord gekopieerd! Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Update v%latestVersion% opgeslagen in: %filePath% (kopieer inhoud → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Downloaden van update v%latestVersion% mislukt. Controleer de Streamer.bot-logs.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, alleen de broadcaster mag updates downloaden!";
            default: return GetMessagesEn(key);
        }
    }

    private string GetMessagesPl(string key)
    {
        switch (key)
        {
            case "aiChatMsgUsage": return "🤖 Użycie: !ai <Twoje pytanie> (np. !ai Wyjaśnij czarne dziury w jednym zdaniu)";
            case "aiChatMsgDisabled": return "⏸️ Czat AI jest obecnie wyłączony.";
            case "aiChatMsgRoleDenied": return "🔒 %user%, !ai jest obecnie dostępne tylko dla: %role%.";
            case "aiChatMsgPromptTooLong": return "✂️ %user%, Twoje pytanie jest za długie (maks. %max% znaków).";
            case "aiChatMsgBusy": return "⏳ %user%, odpowiadam jeszcze na inne pytanie. Spróbuj za chwilę!";
            case "aiChatMsgGlobalCooldown": return "⏱️ %user%, czat AI ma jeszcze %seconds%s czasu odnowienia.";
            case "aiChatMsgUserCooldown": return "⏱️ %user%, poczekaj jeszcze %seconds%s przed kolejnym pytaniem.";
            case "aiChatMsgDailyLimitReached": return "🛑 Osiągnięto dzienny limit zapytań AI (%limit%) (ochrona kosztów). Wróć jutro!";
            case "aiChatMsgMissingApiKey": return "⚠️ Czat AI nie jest jeszcze skonfigurowany (brak klucza API). Sprawdź logi Streamer.bot.";
            case "aiChatMsgApiError": return "⚠️ %user%, AI nie mogło teraz odpowiedzieć. Sprawdź logi Streamer.bot.";
            case "aiChatMsgRateLimited": return "🚦 %user%, dostawca AI zgłasza limit zapytań lub wyczerpany limit. Spróbuj później.";
            case "aiChatMsgEmptyResponse": return "🤔 %user%, AI nie zwróciło użytecznej odpowiedzi.";
            case "aiChatMsgEnabledSet": return "✅ Czat AI (!ai) został włączony.";
            case "aiChatMsgDisabledSet": return "⏸️ Czat AI (!ai) został wyłączony.";
            case "aiChatMsgMemoryCleared": return "🧹 Historia rozmowy AI została wyczyszczona.";
            case "aiChatMsgDailyLimitReset": return "🔄 Dzienny licznik zapytań AI został zresetowany.";
            case "aiChatMsgStats": return "🤖 AI Chat v%version% | Status: %status% | %provider% (%model%) | Dziś: %dailyRequests%/%dailyLimit% (%dailyTokens% tokenów) | Razem: %totalRequests%";
            case "aiChatMsgPermissionDenied": return "❌ %user%, nie masz uprawnień do użycia tej komendy! (Tylko Moderatorzy/Streamer)";
            case "aiChatMsgUpdateAvailable": return "🔔 Dostępna aktualizacja AI Chat! Obecna: v%currentVersion% → Nowa: v%latestVersion% | %url%";
            case "aiChatMsgUpdateUpToDate": return "✅ AI Chat jest aktualny (v%currentVersion%).";
            case "aiChatMsgUpdateCheckFailed": return "⚠️ Sprawdzanie aktualizacji nie powiodło się (obecna: v%currentVersion%). Sprawdź logi Streamer.bot.";
            case "aiChatMsgUpdateDenied": return "❌ %user%, tylko streamer może sprawdzać aktualizacje!";
            case "aiChatMsgUpdateDownloadSuccess": return "📦 Aktualizacja v%latestVersion% zapisana (%filePath%) i skopiowana do schowka! Streamer.bot: Import → Ctrl+V → Import.";
            case "aiChatMsgUpdateDownloadFileOnly": return "📦 Aktualizacja v%latestVersion% zapisana w: %filePath% (skopiuj zawartość → Streamer.bot → Import).";
            case "aiChatMsgUpdateDownloadFailed": return "❌ Pobieranie aktualizacji v%latestVersion% nie powiodło się. Sprawdź logi Streamer.bot.";
            case "aiChatMsgUpdateDownloadDenied": return "❌ %user%, tylko streamer może pobierać aktualizacje!";
            default: return GetMessagesEn(key);
        }
    }

    // =========================================================================
    // SETTINGS MODEL, JSON PERSISTENCE, LEGACY MIGRATION & NATIVE WPF GUI
    // =========================================================================
    public class AiPluginSettings
    {
        public int SchemaVersion { get; set; } = 1;
        public string Provider { get; set; } = DefaultProvider;
        public string Model { get; set; } = "";
        public string FallbackModel { get; set; } = "";
        public string ApiUrl { get; set; } = "";
        public bool AllowInsecureLocalHttp { get; set; } = false;
        public string SystemPrompt { get; set; } = DefaultSystemPrompt;
        public double Temperature { get; set; } = 0.7;
        public int MaxOutputTokens { get; set; } = 250;
        public int GeminiThinkingBudget { get; set; } = -1;
        public string MemoryMode { get; set; } = "channel";
        public int MemoryTurns { get; set; } = 4;
        public bool MentionUser { get; set; } = true;
        public bool StripMarkdown { get; set; } = true;
        public int MaxChatMessages { get; set; } = 1;
        public int TimeoutSeconds { get; set; } = 20;
        public bool Enabled { get; set; } = true;
        public string AllowedRoles { get; set; } = "everyone";
        public int GlobalCooldownSeconds { get; set; } = 10;
        public int UserCooldownSeconds { get; set; } = 30;
        public bool ModBypassCooldown { get; set; } = true;
        public int MaxDailyRequests { get; set; } = 100;
        public int MaxPromptLength { get; set; } = 300;
        public string Language { get; set; } = "";
        public string UpdateChannel { get; set; } = "dev";
        public bool CheckForUpdates { get; set; } = true;
        public bool UpdateNotifyChat { get; set; } = true;
        public bool DebugMode { get; set; } = false;
        public Dictionary<string, string> CustomMessages { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static AiPluginSettings CreateDefaults()
        {
            var s = new AiPluginSettings();
            s.Normalize();
            return s;
        }

        public AiPluginSettings Clone()
        {
            string json = JsonConvert.SerializeObject(this);
            AiPluginSettings c = JsonConvert.DeserializeObject<AiPluginSettings>(json) ?? CreateDefaults();
            c.Normalize();
            return c;
        }

        public void Normalize()
        {
            SchemaVersion = 1;
            Provider = string.IsNullOrWhiteSpace(Provider) ? DefaultProvider : Provider.Trim().ToLowerInvariant();
            Model = (Model ?? "").Trim();
            FallbackModel = (FallbackModel ?? "").Trim();
            ApiUrl = (ApiUrl ?? "").Trim();
            SystemPrompt = string.IsNullOrWhiteSpace(SystemPrompt) ? DefaultSystemPrompt : SystemPrompt.Trim();
            if (Temperature < 0.0) Temperature = 0.0;
            if (Temperature > 2.0) Temperature = 2.0;
            if (MaxOutputTokens < 16) MaxOutputTokens = 16;
            if (MaxOutputTokens > MaxOutputTokensHardCap) MaxOutputTokens = MaxOutputTokensHardCap;
            if (GeminiThinkingBudget < -1) GeminiThinkingBudget = -1;
            if (GeminiThinkingBudget > 24576) GeminiThinkingBudget = 24576;
            MemoryMode = string.IsNullOrWhiteSpace(MemoryMode) ? "channel" : MemoryMode.Trim().ToLowerInvariant();
            if (MemoryTurns < 0) MemoryTurns = 0;
            if (MemoryTurns > MaxMemoryTurnsHardCap) MemoryTurns = MaxMemoryTurnsHardCap;
            if (MaxChatMessages < 1) MaxChatMessages = 1;
            if (MaxChatMessages > MaxChatMessagesHardCap) MaxChatMessages = MaxChatMessagesHardCap;
            if (TimeoutSeconds < 5) TimeoutSeconds = 5;
            if (TimeoutSeconds > 60) TimeoutSeconds = 60;
            AllowedRoles = string.IsNullOrWhiteSpace(AllowedRoles) ? "everyone" : AllowedRoles.Trim().ToLowerInvariant();
            if (GlobalCooldownSeconds < 0) GlobalCooldownSeconds = 0;
            if (GlobalCooldownSeconds > 3600) GlobalCooldownSeconds = 3600;
            if (UserCooldownSeconds < 0) UserCooldownSeconds = 0;
            if (UserCooldownSeconds > 3600) UserCooldownSeconds = 3600;
            if (MaxDailyRequests < 0) MaxDailyRequests = 0;
            if (MaxDailyRequests > 100000) MaxDailyRequests = 100000;
            if (MaxPromptLength < 20) MaxPromptLength = 20;
            if (MaxPromptLength > MaxPromptLengthHardCap) MaxPromptLength = MaxPromptLengthHardCap;
            Language = string.IsNullOrWhiteSpace(Language) ? "" : Language.Trim().ToLowerInvariant();
            UpdateChannel = string.Equals((UpdateChannel ?? "").Trim(), "stable", StringComparison.OrdinalIgnoreCase) ? "stable" : "dev";
            if (CustomMessages == null) CustomMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            else CustomMessages = new Dictionary<string, string>(CustomMessages, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static AiPluginSettings _cachedSettingsObj = null;

    protected virtual string GetSettingsFilePath()
    {
        return Path.Combine(GetDataDirectory(), SettingsFileName);
    }

    protected virtual string GetSettingsBackupsDirectory()
    {
        return Path.Combine(GetDataDirectory(), PluginBackupsFolderName);
    }

    protected virtual bool HasSettingsFile()
    {
        return File.Exists(GetSettingsFilePath());
    }

    protected AiPluginSettings LoadSettingsFromDiskCached(bool forceReload = false)
    {
        try
        {
            string path = GetSettingsFilePath();
            if (!File.Exists(path))
            {
                if (HasLegacySettings())
                {
                    AiPluginSettings migrated = AiPluginSettings.CreateDefaults();
                    ApplyLegacySettingsTo(migrated);
                    migrated.Normalize();
                    SaveSettingsWithBackup(migrated, false);
                    return migrated;
                }
                return AiPluginSettings.CreateDefaults();
            }

            DateTime mtime = File.GetLastWriteTimeUtc(path);
            lock (SettingsCacheLock)
            {
                if (!forceReload && _cachedSettingsObj != null && _cachedSettingsPath == path && _cachedSettingsMtimeUtc == mtime)
                    return _cachedSettingsObj;
            }

            string json = File.ReadAllText(path, Encoding.UTF8);
            AiPluginSettings loaded = JsonConvert.DeserializeObject<AiPluginSettings>(json) ?? AiPluginSettings.CreateDefaults();
            loaded.Normalize();
            lock (SettingsCacheLock)
            {
                _cachedSettingsObj = loaded;
                _cachedSettingsPath = path;
                _cachedSettingsMtimeUtc = mtime;
            }
            return loaded;
        }
        catch
        {
            return AiPluginSettings.CreateDefaults();
        }
    }

    protected bool SaveSettingsWithBackup(AiPluginSettings settings, bool createBackup = true)
    {
        try
        {
            if (settings == null) settings = AiPluginSettings.CreateDefaults();
            settings.Normalize();
            string dataDir = GetDataDirectory();
            Directory.CreateDirectory(dataDir);
            string path = GetSettingsFilePath();

            if (createBackup && File.Exists(path))
            {
                string bDir = GetSettingsBackupsDirectory();
                Directory.CreateDirectory(bDir);
                string stamp = GetUtcNow().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string bPath = Path.Combine(bDir, "settings_" + stamp + ".json");
                int suffix = 1;
                while (File.Exists(bPath) && suffix <= 999)
                {
                    bPath = Path.Combine(bDir, "settings_" + stamp + "_" + suffix.ToString("000", CultureInfo.InvariantCulture) + ".json");
                    suffix++;
                }
                File.Copy(path, bPath, true);
                try
                {
                    string[] files = Directory.GetFiles(bDir, "settings_*.json");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < files.Length - MaxSettingsBackups; i++)
                    {
                        try { File.Delete(files[i]); } catch { }
                    }
                }
                catch { }
            }

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(settings, Formatting.Indented), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);

            DateTime mtime = File.GetLastWriteTimeUtc(path);
            lock (SettingsCacheLock)
            {
                _cachedSettingsObj = settings.Clone();
                _cachedSettingsPath = path;
                _cachedSettingsMtimeUtc = mtime;
            }
            SetVar(VarLanguage, settings.Language);
            SetVar(VarUpdateChannel, settings.UpdateChannel);
            SetVar(VarCheckForUpdates, settings.CheckForUpdates ? "true" : "false");
            SetVar(VarUpdateNotifyChat, settings.UpdateNotifyChat ? "true" : "false");
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} SaveSettingsWithBackup failed: {SanitizeLogText(ex.Message)}");
            return false;
        }
    }

    private string GetLegacyOrCurrentGlobal(string unifiedKey)
    {
        string v = GetGlobalStringRaw(unifiedKey);
        if (!string.IsNullOrWhiteSpace(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringRaw(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    private string GetLegacyOrCurrentGlobalPreserveSpaces(string unifiedKey)
    {
        string v = GetGlobalStringPreserveSpaces(unifiedKey);
        if (!string.IsNullOrWhiteSpace(v)) return v;
        if (unifiedKey != null && unifiedKey.StartsWith(GlobalPrefix, StringComparison.Ordinal))
            return GetGlobalStringPreserveSpaces(LegacyGlobalPrefix + unifiedKey.Substring(GlobalPrefix.Length));
        return "";
    }

    protected bool HasLegacySettings()
    {
        string[] legacyVars = new string[]
        {
            VarProvider, VarModel, VarFallbackModel, VarApiUrl, VarAllowInsecureLocalHttp, VarSystemPrompt,
            VarTemperature, VarMaxOutputTokens, VarGeminiThinkingBudget, VarMemoryMode, VarMemoryTurns,
            VarMentionUser, VarStripMarkdown, VarMaxChatMessages, VarTimeoutSeconds, VarEnabled,
            VarAllowedRoles, VarGlobalCooldownSeconds, VarUserCooldownSeconds, VarModBypassCooldown,
            VarMaxDailyRequests, VarMaxPromptLength, VarLanguage, VarUpdateChannel, VarCheckForUpdates, VarUpdateNotifyChat
        };
        for (int i = 0; i < legacyVars.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobal(legacyVars[i])))
                return true;
        }
        for (int i = 0; i < AiMessageKeys.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + AiMessageKeys[i])))
                return true;
        }
        return false;
    }

    private void ApplyLegacySettingsTo(AiPluginSettings target)
    {
        if (target == null) return;

        string sVal;
        int iVal;
        double dVal;

        sVal = GetLegacyOrCurrentGlobal(VarProvider); if (!string.IsNullOrEmpty(sVal)) target.Provider = NormalizeProvider(sVal);
        sVal = GetLegacyOrCurrentGlobal(VarModel); if (!string.IsNullOrEmpty(sVal)) target.Model = sVal;
        sVal = GetLegacyOrCurrentGlobal(VarFallbackModel); if (!string.IsNullOrEmpty(sVal)) target.FallbackModel = sVal;
        sVal = GetLegacyOrCurrentGlobal(VarApiUrl); if (!string.IsNullOrEmpty(sVal)) target.ApiUrl = sVal;
        sVal = GetLegacyOrCurrentGlobal(VarAllowInsecureLocalHttp); if (!string.IsNullOrEmpty(sVal)) target.AllowInsecureLocalHttp = ParseBoolString(sVal, target.AllowInsecureLocalHttp);
        sVal = GetLegacyOrCurrentGlobalPreserveSpaces(VarSystemPrompt); if (!string.IsNullOrWhiteSpace(sVal)) target.SystemPrompt = sVal.Trim();
        sVal = GetLegacyOrCurrentGlobal(VarTemperature); if (!string.IsNullOrEmpty(sVal) && double.TryParse(sVal.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out dVal)) target.Temperature = dVal;
        sVal = GetLegacyOrCurrentGlobal(VarMaxOutputTokens); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.MaxOutputTokens = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarGeminiThinkingBudget); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.GeminiThinkingBudget = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarMemoryMode); if (!string.IsNullOrEmpty(sVal)) target.MemoryMode = NormalizeMemoryMode(sVal);
        sVal = GetLegacyOrCurrentGlobal(VarMemoryTurns); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.MemoryTurns = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarMentionUser); if (!string.IsNullOrEmpty(sVal)) target.MentionUser = ParseBoolString(sVal, target.MentionUser);
        sVal = GetLegacyOrCurrentGlobal(VarStripMarkdown); if (!string.IsNullOrEmpty(sVal)) target.StripMarkdown = ParseBoolString(sVal, target.StripMarkdown);
        sVal = GetLegacyOrCurrentGlobal(VarMaxChatMessages); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.MaxChatMessages = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarTimeoutSeconds); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.TimeoutSeconds = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarEnabled); if (!string.IsNullOrEmpty(sVal)) target.Enabled = ParseBoolString(sVal, target.Enabled);
        sVal = GetLegacyOrCurrentGlobal(VarAllowedRoles); if (!string.IsNullOrEmpty(sVal)) target.AllowedRoles = NormalizeAllowedRoles(sVal);
        sVal = GetLegacyOrCurrentGlobal(VarGlobalCooldownSeconds); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.GlobalCooldownSeconds = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarUserCooldownSeconds); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.UserCooldownSeconds = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarModBypassCooldown); if (!string.IsNullOrEmpty(sVal)) target.ModBypassCooldown = ParseBoolString(sVal, target.ModBypassCooldown);
        sVal = GetLegacyOrCurrentGlobal(VarMaxDailyRequests); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.MaxDailyRequests = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarMaxPromptLength); if (!string.IsNullOrEmpty(sVal) && int.TryParse(sVal, NumberStyles.Integer, CultureInfo.InvariantCulture, out iVal)) target.MaxPromptLength = iVal;
        sVal = GetLegacyOrCurrentGlobal(VarLanguage); if (!string.IsNullOrEmpty(sVal)) target.Language = NormalizeLanguage(sVal);
        sVal = GetLegacyOrCurrentGlobal(VarUpdateChannel); if (!string.IsNullOrEmpty(sVal)) target.UpdateChannel = NormalizeUpdateChannel(sVal);
        sVal = GetLegacyOrCurrentGlobal(VarCheckForUpdates); if (!string.IsNullOrEmpty(sVal)) target.CheckForUpdates = ParseBoolString(sVal, target.CheckForUpdates);
        sVal = GetLegacyOrCurrentGlobal(VarUpdateNotifyChat); if (!string.IsNullOrEmpty(sVal)) target.UpdateNotifyChat = ParseBoolString(sVal, target.UpdateNotifyChat);

        if (target.CustomMessages == null)
            target.CustomMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < AiMessageKeys.Length; i++)
        {
            string k = AiMessageKeys[i];
            string custom = GetLegacyOrCurrentGlobalPreserveSpaces(GlobalPrefix + k);
            if (!string.IsNullOrWhiteSpace(custom))
                target.CustomMessages[k] = custom;
        }
        target.Normalize();
    }

    private static readonly string[] AiMessageKeys = new string[]
    {
        "aiChatMsgUsage", "aiChatMsgDisabled", "aiChatMsgRoleDenied", "aiChatMsgPromptTooLong",
        "aiChatMsgBusy", "aiChatMsgGlobalCooldown", "aiChatMsgUserCooldown", "aiChatMsgDailyLimitReached",
        "aiChatMsgMissingApiKey", "aiChatMsgApiError", "aiChatMsgRateLimited", "aiChatMsgEmptyResponse",
        "aiChatMsgEnabledSet", "aiChatMsgDisabledSet", "aiChatMsgMemoryCleared", "aiChatMsgDailyLimitReset",
        "aiChatMsgStats", "aiChatMsgPermissionDenied", "aiChatMsgUpdateAvailable", "aiChatMsgUpdateUpToDate",
        "aiChatMsgUpdateCheckFailed", "aiChatMsgUpdateDenied", "aiChatMsgUpdateDownloadSuccess",
        "aiChatMsgUpdateDownloadFileOnly", "aiChatMsgUpdateDownloadFailed", "aiChatMsgUpdateDownloadDenied"
    };

    private string GetBuiltInMessageForLang(string key, string lang)
    {
        switch ((lang ?? "de").Trim().ToLowerInvariant())
        {
            case "de": return GetMessagesDe(key);
            case "es": return GetMessagesEs(key);
            case "fr": return GetMessagesFr(key);
            case "pt-br": return GetMessagesPtBr(key);
            case "tr": return GetMessagesTr(key);
            case "nl": return GetMessagesNl(key);
            case "pl": return GetMessagesPl(key);
            default: return GetMessagesEn(key);
        }
    }

    private ImageSource CreateAiWindowIcon()
    {
        try
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(145, 70, 255)), null, new Rect(2, 2, 28, 28), 7, 7);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(22, 22, 30)), null, new Rect(7, 9, 18, 13), 4, 4);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(96, 165, 250)), null, new Point(12.5, 15.5), 2.2, 2.2);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(96, 165, 250)), null, new Point(19.5, 15.5), 2.2, 2.2);
            }
            var bmp = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private void RunSettingsGuiThread()
    {
        try
        {
            Window win = BuildSettingsWindow();
            lock (StateLock) { _activeSettingsWindow = win; }
            win.Closed += delegate
            {
                lock (StateLock) { if (_activeSettingsWindow == win) _activeSettingsWindow = null; }
                try { Dispatcher.CurrentDispatcher.InvokeShutdown(); } catch { }
            };
            win.Show();
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} WPF Settings GUI error: {SanitizeLogText(ex.Message)}");
        }
    }

    private class PluginVarDescriptor
    {
        public string Key { get; set; }
        public string Category { get; set; }
        public string Type { get; set; } // "int", "long", "bool", "string"
        public string DefaultValue { get; set; }
        public string Description { get; set; }
        public bool Persisted { get; set; }

        public PluginVarDescriptor(string key, string category, string type, string defaultValue, string description, bool persisted = true)
        {
            Key = key;
            Category = category;
            Type = type;
            DefaultValue = defaultValue;
            Description = description;
            Persisted = persisted;
        }
    }

    private PluginVarDescriptor[] GetKnownPluginVariables()
    {
        var list = new List<PluginVarDescriptor>
        {
            new PluginVarDescriptor(VarRuntimeEnabled, "Runtime & Status", "bool", "true", "Runtime-Toggle: AI Chat aktuell aktiviert (true / false)"),
            new PluginVarDescriptor(VarLastGlobalIso, "Runtime & Status", "string", "", "Zeitpunkt der letzten globalen AI-Anfrage (ISO-8601 UTC)"),
            new PluginVarDescriptor(VarDailyDateUtc, "Nutzung & Quotas", "string", "", "Aktuelles UTC-Datum der Tagesstatistik (yyyy-MM-dd)"),
            new PluginVarDescriptor(VarDailyRequests, "Nutzung & Quotas", "int", "0", "Anzahl AI-Anfragen heute"),
            new PluginVarDescriptor(VarDailyInputTokens, "Nutzung & Quotas", "int", "0", "Verbrauchte Input-Tokens heute"),
            new PluginVarDescriptor(VarDailyOutputTokens, "Nutzung & Quotas", "int", "0", "Verbrauchte Output-Tokens heute"),
            new PluginVarDescriptor(VarTotalRequests, "Nutzung & Quotas", "int", "0", "Gesamtanzahl AI-Anfragen"),
            new PluginVarDescriptor(VarTotalInputTokens, "Nutzung & Quotas", "int", "0", "Gesamte Input-Tokens"),
            new PluginVarDescriptor(VarTotalOutputTokens, "Nutzung & Quotas", "int", "0", "Gesamte Output-Tokens"),
            new PluginVarDescriptor(VarMemoryChannel, "Memory", "string", "[]", "Kanalweiter Gesprächsverlauf (JSON-Array)"),
            new PluginVarDescriptor(VarMemoryUserKeys, "Memory", "string", "[]", "Liste getrackter User-Memory-Keys (JSON-Array)"),
            new PluginVarDescriptor(VarLanguage, "Konfiguration (Legacy)", "string", "de", "Gespeicherte Sprache (Legacy / Sync)"),
            new PluginVarDescriptor(VarProvider, "Konfiguration (Legacy)", "string", "gemini", "AI-Provider (gemini, openai, anthropic, ...)"),
            new PluginVarDescriptor(VarModel, "Konfiguration (Legacy)", "string", "", "Primäres AI-Modell"),
            new PluginVarDescriptor(VarFallbackModel, "Konfiguration (Legacy)", "string", "", "Fallback-Modell"),
            new PluginVarDescriptor(VarApiUrl, "Konfiguration (Legacy)", "string", "", "Custom API-Endpunkt URL"),
            new PluginVarDescriptor(VarAllowInsecureLocalHttp, "Konfiguration (Legacy)", "bool", "false", "Lokales HTTP (localhost) erlauben"),
            new PluginVarDescriptor(VarSystemPrompt, "Konfiguration (Legacy)", "string", "", "System-Prompt / Persönlichkeit"),
            new PluginVarDescriptor(VarTemperature, "Konfiguration (Legacy)", "string", "0.7", "Kreativität / Temperature"),
            new PluginVarDescriptor(VarMaxOutputTokens, "Konfiguration (Legacy)", "int", "300", "Maximale Ausgabe-Tokens"),
            new PluginVarDescriptor(VarGeminiThinkingBudget, "Konfiguration (Legacy)", "int", "0", "Gemini Thinking-Budget"),
            new PluginVarDescriptor(VarMemoryMode, "Konfiguration (Legacy)", "string", "off", "Memory-Modus (off, channel, user)"),
            new PluginVarDescriptor(VarMemoryTurns, "Konfiguration (Legacy)", "int", "6", "Anzahl gespeicherter Memory-Turns"),
            new PluginVarDescriptor(VarMentionUser, "Konfiguration (Legacy)", "bool", "true", "User in Chat-Antwort erwähnen (@user)"),
            new PluginVarDescriptor(VarStripMarkdown, "Konfiguration (Legacy)", "bool", "true", "Markdown aus Antworten entfernen"),
            new PluginVarDescriptor(VarMaxChatMessages, "Konfiguration (Legacy)", "int", "2", "Max. aufgeteilte Chat-Nachrichten"),
            new PluginVarDescriptor(VarTimeoutSeconds, "Konfiguration (Legacy)", "int", "25", "HTTP-Timeout in Sekunden"),
            new PluginVarDescriptor(VarEnabled, "Konfiguration (Legacy)", "bool", "true", "AI Chat aktiviert (Legacy)"),
            new PluginVarDescriptor(VarAllowedRoles, "Konfiguration (Legacy)", "string", "everyone", "Erlaubte Rollen (everyone, vip, sub, mod, broadcaster)"),
            new PluginVarDescriptor(VarGlobalCooldownSeconds, "Konfiguration (Legacy)", "int", "10", "Globaler Cooldown in Sekunden"),
            new PluginVarDescriptor(VarUserCooldownSeconds, "Konfiguration (Legacy)", "int", "30", "User-Cooldown in Sekunden"),
            new PluginVarDescriptor(VarModBypassCooldown, "Konfiguration (Legacy)", "bool", "true", "Mods/Broadcaster umgehen Cooldown"),
            new PluginVarDescriptor(VarMaxDailyRequests, "Konfiguration (Legacy)", "int", "200", "Tageslimit für AI-Anfragen (0 = unbegrenzt)"),
            new PluginVarDescriptor(VarMaxPromptLength, "Konfiguration (Legacy)", "int", "350", "Maximale Prompt-Länge in Zeichen"),
            new PluginVarDescriptor(VarCheckForUpdates, "Updater & System", "bool", "true", "Automatische Update-Prüfung aktiv"),
            new PluginVarDescriptor(VarUpdateNotifyChat, "Updater & System", "bool", "true", "Update-Hinweis im Chat senden"),
            new PluginVarDescriptor(VarUpdateChannel, "Updater & System", "string", "dev", "Aktiver Update-Kanal (stable / dev)"),
            new PluginVarDescriptor(VarScriptVersion, "Updater & System", "string", ScriptVersion, "Installierte Script-Version"),
            new PluginVarDescriptor(VarLatestVersion, "Updater & System", "string", "", "Zuletzt ermittelte Zielversion"),
            new PluginVarDescriptor(VarUpdateAvailable, "Updater & System", "string", "false", "Update verfügbar (true / false)"),
            new PluginVarDescriptor(VarLastUpdateCheckIso, "Updater & System", "string", "", "Letzte Update-Prüfung (ISO-8601 UTC)"),
            new PluginVarDescriptor(VarLastManualUpdateIso, "Updater & System", "string", "", "Letzte manuelle Update-Prüfung"),
            new PluginVarDescriptor(VarLastDevCommitSha, "Updater & System", "string", "", "Installierter Dev-Commit-SHA"),
            new PluginVarDescriptor(VarLatestDevCommitSha, "Updater & System", "string", "", "Aktuellster Dev-Commit-SHA auf GitHub")
        };
        try
        {
            List<string> userKeys = LoadTrackedUserMemoryKeysLocked();
            if (userKeys != null)
            {
                for (int i = 0; i < userKeys.Count; i++)
                {
                    string uk = userKeys[i];
                    if (!string.IsNullOrWhiteSpace(uk))
                        list.Add(new PluginVarDescriptor(uk, "Memory", "string", "[]", "Gespeicherter User-Gesprächsverlauf (JSON)"));
                }
            }
        }
        catch { }
        return list.ToArray();
    }

    private string ReadLivePluginVariable(string key, string type, bool persisted)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<int>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<long>(key, persisted).ToString(CultureInfo.InvariantCulture);
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
                return CPH.GetGlobalVar<bool>(key, persisted) ? "true" : "false";
            object rawObj = CPH.GetGlobalVar<object>(key, persisted);
            return rawObj != null ? rawObj.ToString() : "";
        }
        catch
        {
            return "";
        }
    }

    private bool WriteLivePluginVariable(string key, string type, string rawValue, bool persisted, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(key))
        {
            error = "Variablenname darf nicht leer sein.";
            return false;
        }
        string cleanKey = key.Trim();
        try
        {
            if (string.Equals(type, "int", StringComparison.OrdinalIgnoreCase))
            {
                int parsedInt;
                if (!int.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedInt))
                {
                    error = "Ungültige Ganzzahl für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedInt, persisted);
                return true;
            }
            if (string.Equals(type, "long", StringComparison.OrdinalIgnoreCase))
            {
                long parsedLong;
                if (!long.TryParse((rawValue ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedLong))
                {
                    error = "Ungültige Ganzzahl (long) für '" + cleanKey + "'.";
                    return false;
                }
                CPH.SetGlobalVar(cleanKey, parsedLong, persisted);
                return true;
            }
            if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
            {
                string trimmed = (rawValue ?? "").Trim();
                bool parsedBool = string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
                                  trimmed == "1" ||
                                  string.Equals(trimmed, "yes", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(trimmed, "on", StringComparison.OrdinalIgnoreCase);
                CPH.SetGlobalVar(cleanKey, parsedBool, persisted);
                return true;
            }
            CPH.SetGlobalVar(cleanKey, rawValue ?? "", persisted);
            return true;
        }
        catch (Exception ex)
        {
            error = SanitizeLogText(ex.Message);
            return false;
        }
    }

    protected virtual string BuildSettingsXaml()
    {
        return @"<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""AI Chat (!ai) — Einstellungen"" Width=""1040"" Height=""700"" MinWidth=""920"" MinHeight=""620""
        WindowStartupLocation=""CenterScreen"" Background=""#1C1C23"" Foreground=""#F0F0F8"" FontFamily=""Segoe UI"" FontSize=""13""
        UseLayoutRounding=""True"" SnapsToDevicePixels=""True"">
  <Window.Resources>
    <SolidColorBrush x:Key=""BgWindow"" Color=""#1C1C23""/>
    <SolidColorBrush x:Key=""BgBar"" Color=""#16161C""/>
    <SolidColorBrush x:Key=""BgNav"" Color=""#191920""/>
    <SolidColorBrush x:Key=""BgCard"" Color=""#23232D""/>
    <SolidColorBrush x:Key=""BgInput"" Color=""#17171E""/>
    <SolidColorBrush x:Key=""BorderSubtle"" Color=""#323242""/>
    <SolidColorBrush x:Key=""BorderInput"" Color=""#3A3A4C""/>
    <SolidColorBrush x:Key=""AccentPurple"" Color=""#9146FF""/>
    <SolidColorBrush x:Key=""AccentPurpleHover"" Color=""#A970FF""/>
    <SolidColorBrush x:Key=""TextPrimary"" Color=""#F0F0F8""/>
    <SolidColorBrush x:Key=""TextMuted"" Color=""#9A9AB0""/>

    <Style x:Key=""CardStyle"" TargetType=""Border"">
      <Setter Property=""Background"" Value=""{StaticResource BgCard}""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderSubtle}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""CornerRadius"" Value=""8""/>
      <Setter Property=""Padding"" Value=""16""/>
    </Style>
    <Style x:Key=""CardTitleStyle"" TargetType=""TextBlock"">
      <Setter Property=""FontSize"" Value=""12""/>
      <Setter Property=""FontWeight"" Value=""Bold""/>
      <Setter Property=""Foreground"" Value=""#D7C2FF""/>
      <Setter Property=""Margin"" Value=""0,0,0,10""/>
    </Style>
    <Style x:Key=""HintStyle"" TargetType=""TextBlock"">
      <Setter Property=""FontSize"" Value=""11""/>
      <Setter Property=""Foreground"" Value=""{StaticResource TextMuted}""/>
      <Setter Property=""TextWrapping"" Value=""Wrap""/>
    </Style>
    <Style x:Key=""DarkTextBox"" TargetType=""TextBox"">
      <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
      <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
      <Setter Property=""CaretBrush"" Value=""#A970FF""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderInput}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""TextBox"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""5"">
              <ScrollViewer x:Name=""PART_ContentHost"" Margin=""0""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsFocused"" Value=""True""><Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/></Trigger>
              <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""DarkPasswordBox"" TargetType=""PasswordBox"">
      <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
      <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
      <Setter Property=""CaretBrush"" Value=""#A970FF""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderInput}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""PasswordBox"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""5"">
              <ScrollViewer x:Name=""PART_ContentHost"" Margin=""0""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsFocused"" Value=""True""><Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/></Trigger>
              <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""DarkButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""#272733""/>
      <Setter Property=""Foreground"" Value=""#E8E8F4""/>
      <Setter Property=""BorderBrush"" Value=""#3C3C4E""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""12,6""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#333344""/></Trigger>
              <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""bd"" Property=""Opacity"" Value=""0.85""/></Trigger>
              <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""PrimaryButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#9146FF""/>
      <Setter Property=""BorderBrush"" Value=""#A970FF""/>
      <Setter Property=""Foreground"" Value=""#FFFFFF""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#A970FF""/></Trigger>
              <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#772CE8""/></Trigger>
              <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""GreenButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#143222""/>
      <Setter Property=""BorderBrush"" Value=""#22C55E""/>
      <Setter Property=""Foreground"" Value=""#86EFAC""/>
    </Style>
    <Style x:Key=""AmberButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#2E2414""/>
      <Setter Property=""BorderBrush"" Value=""#F59E0B""/>
      <Setter Property=""Foreground"" Value=""#FCD34D""/>
    </Style>
    <Style x:Key=""DangerButton"" TargetType=""Button"" BasedOn=""{StaticResource DarkButton}"">
      <Setter Property=""Background"" Value=""#331A1D""/>
      <Setter Property=""BorderBrush"" Value=""#EF4444""/>
      <Setter Property=""Foreground"" Value=""#FCA5A5""/>
    </Style>
    <Style x:Key=""NavButton"" TargetType=""Button"">
      <Setter Property=""Background"" Value=""Transparent""/>
      <Setter Property=""Foreground"" Value=""#9A9AB0""/>
      <Setter Property=""BorderBrush"" Value=""Transparent""/>
      <Setter Property=""BorderThickness"" Value=""0,0,0,2.5""/>
      <Setter Property=""Padding"" Value=""14,10""/>
      <Setter Property=""FontSize"" Value=""12.5""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Button"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#22222C""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""PurpleSlider"" TargetType=""Slider"">
      <Setter Property=""Minimum"" Value=""0""/>
      <Setter Property=""Maximum"" Value=""100""/>
      <Setter Property=""Height"" Value=""22""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""Slider"">
            <Grid VerticalAlignment=""Center"">
              <Border Height=""8"" CornerRadius=""4"" Background=""#15151C"" BorderBrush=""#2E2E3D"" BorderThickness=""1""/>
              <Track x:Name=""PART_Track"">
                <Track.DecreaseRepeatButton>
                  <RepeatButton Command=""Slider.DecreaseLarge"" Focusable=""False"">
                    <RepeatButton.Template>
                      <ControlTemplate TargetType=""RepeatButton"">
                        <Border Height=""8"" CornerRadius=""4,0,0,4"" Background=""#9146FF""/>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton>
                  <RepeatButton Command=""Slider.IncreaseLarge"" Focusable=""False"">
                    <RepeatButton.Template>
                      <ControlTemplate TargetType=""RepeatButton"">
                        <Border Height=""8"" Background=""Transparent""/>
                      </ControlTemplate>
                    </RepeatButton.Template>
                  </RepeatButton>
                </Track.IncreaseRepeatButton>
                <Track.Thumb>
                  <Thumb Width=""16"" Height=""16"">
                    <Thumb.Template>
                      <ControlTemplate TargetType=""Thumb"">
                        <Ellipse Fill=""#A970FF"" Stroke=""#FFFFFF"" StrokeThickness=""1.5""/>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType=""CheckBox"">
      <Setter Property=""Foreground"" Value=""#E6E6F2""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""CheckBox"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""box"" Width=""17"" Height=""17"" CornerRadius=""4"" Background=""#16161D"" BorderBrush=""#52526B"" BorderThickness=""1.5"" Margin=""0,0,9,0"" VerticalAlignment=""Center"">
                <TextBlock x:Name=""chk"" Text=""✓"" Foreground=""#FFFFFF"" FontSize=""11"" FontWeight=""Bold"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""box"" Property=""Background"" Value=""#9146FF""/>
                <Setter TargetName=""box"" Property=""BorderBrush"" Value=""#A970FF""/>
                <Setter TargetName=""chk"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""box"" Property=""BorderBrush"" Value=""#A970FF""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType=""RadioButton"">
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""FontWeight"" Value=""SemiBold""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""RadioButton"">
            <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
              <Border x:Name=""outer"" Width=""16"" Height=""16"" CornerRadius=""8"" Background=""#16161D"" BorderBrush=""#6A6A84"" BorderThickness=""2"" Margin=""0,0,9,0"" VerticalAlignment=""Center"">
                <Ellipse x:Name=""dot"" Width=""7"" Height=""7"" Fill=""#A970FF"" Visibility=""Collapsed""/>
              </Border>
              <ContentPresenter VerticalAlignment=""Center""/>
            </StackPanel>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsChecked"" Value=""True"">
                <Setter TargetName=""outer"" Property=""BorderBrush"" Value=""#A970FF""/>
                <Setter TargetName=""dot"" Property=""Visibility"" Value=""Visible""/>
              </Trigger>
              <Trigger Property=""IsMouseOver"" Value=""True"">
                <Setter TargetName=""outer"" Property=""BorderBrush"" Value=""#A970FF""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType=""ComboBoxItem"">
      <Setter Property=""Background"" Value=""#1C1C23""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""Padding"" Value=""10,6""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBoxItem"">
            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#3A285C""/></Trigger>
              <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#4D3182""/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key=""DarkComboBox"" TargetType=""ComboBox"">
      <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
      <Setter Property=""MinHeight"" Value=""32""/>
      <Setter Property=""Foreground"" Value=""#F0F0F8""/>
      <Setter Property=""BorderBrush"" Value=""{StaticResource BorderInput}""/>
      <Setter Property=""BorderThickness"" Value=""1""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ComboBox"">
            <Grid MinHeight=""32"">
              <ToggleButton x:Name=""ToggleButton"" Focusable=""False"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"" ClickMode=""Press"">
                <ToggleButton.Template>
                  <ControlTemplate TargetType=""ToggleButton"">
                    <Border x:Name=""bd"" Background=""#17171E"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" CornerRadius=""5"">
                      <Grid>
                        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""28""/></Grid.ColumnDefinitions>
                        <TextBlock Grid.Column=""1"" Text=""▾"" Foreground=""#A8A8C0"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" FontSize=""12""/>
                      </Grid>
                    </Border>
                    <ControlTemplate.Triggers>
                      <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/></Trigger>
                      <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#9146FF""/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </ToggleButton.Template>
              </ToggleButton>
              <ContentPresenter IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" Margin=""10,0,28,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
              <Popup IsOpen=""{TemplateBinding IsDropDownOpen}"" Placement=""Bottom"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""240"" Background=""#1C1C23"" BorderBrush=""#52526B"" BorderThickness=""1"" CornerRadius=""6"" Margin=""0,2,0,0"" Padding=""2"">
                  <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                    <ItemsPresenter/>
                  </ScrollViewer>
                </Border>
              </Popup>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType=""ListBoxItem"">
      <Setter Property=""Foreground"" Value=""#D4D4E4""/>
      <Setter Property=""Padding"" Value=""8,5""/>
      <Setter Property=""Cursor"" Value=""Hand""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ListBoxItem"">
            <Border x:Name=""bd"" Background=""Transparent"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"" Margin=""0,1"">
              <ContentPresenter/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""bd"" Property=""Background"" Value=""#282836""/></Trigger>
              <Trigger Property=""IsSelected"" Value=""True"">
                <Setter TargetName=""bd"" Property=""Background"" Value=""#3A285C""/>
                <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                <Setter Property=""FontWeight"" Value=""SemiBold""/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType=""ScrollBar"">
      <Setter Property=""Width"" Value=""8""/>
      <Setter Property=""MinWidth"" Value=""8""/>
      <Setter Property=""Background"" Value=""#15151C""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ScrollBar"">
            <Border Background=""#15151C"" CornerRadius=""4"" Margin=""2,0,0,0"">
              <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType=""Thumb"">
                        <Border x:Name=""thumbBd"" Background=""#3A3A4E"" CornerRadius=""4""/>
                        <ControlTemplate.Triggers>
                          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""thumbBd"" Property=""Background"" Value=""#9146FF""/></Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Border>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>

  <DockPanel>
    <!-- HEADER -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgBar}"" BorderBrush=""#2A2A36"" BorderThickness=""0,0,0,1"" Padding=""18,11"">
      <DockPanel>
        <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
          <TextBlock Text=""🤖 AI Chat (!ai)"" FontSize=""15.5"" FontWeight=""Bold"" VerticalAlignment=""Center"" Margin=""0,0,10,0""/>
          <Border Background=""#2E2248"" BorderBrush=""#6B3FA0"" BorderThickness=""1"" CornerRadius=""10"" Padding=""9,2"" Margin=""0,0,8,0"" VerticalAlignment=""Center"">
            <TextBlock x:Name=""TxtVerBadge"" Text=""v1.1.0-dev"" Foreground=""#C49BFF"" FontSize=""11"" FontWeight=""Bold""/>
          </Border>
          <Border x:Name=""BdChanBadge"" Background=""#3A2B12"" BorderBrush=""#B47409"" BorderThickness=""1"" CornerRadius=""10"" Padding=""9,2"" VerticalAlignment=""Center"">
            <TextBlock x:Name=""TxtChanBadge"" Text=""CHANNEL: DEV"" Foreground=""#FBBF24"" FontSize=""11"" FontWeight=""Bold""/>
          </Border>
        </StackPanel>
      </DockPanel>
    </Border>

    <!-- NAVIGATION -->
    <Border DockPanel.Dock=""Top"" Background=""{StaticResource BgNav}"" BorderBrush=""#2A2A36"" BorderThickness=""0,0,0,1"" Padding=""12,0"">
      <StackPanel Orientation=""Horizontal"">
        <Button x:Name=""NavBtn0"" Tag=""i18n:nav.tab0"" Content=""1. Provider &amp; API"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn1"" Tag=""i18n:nav.tab1"" Content=""2. Schutz &amp; Chat"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn2"" Tag=""i18n:nav.tab2"" Content=""3. Sprache &amp; Texte"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn3"" Tag=""i18n:nav.tab3"" Content=""4. Update &amp; Kanal"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn4"" Tag=""i18n:nav.tab4"" Content=""5. System &amp; Status"" Style=""{StaticResource NavButton}""/>
        <Button x:Name=""NavBtn5"" Tag=""i18n:nav.tab5"" Content=""6. Changelog"" Style=""{StaticResource NavButton}""/>
      </StackPanel>
    </Border>

    <!-- FOOTER -->
    <Border DockPanel.Dock=""Bottom"" Background=""{StaticResource BgBar}"" BorderBrush=""#2A2A36"" BorderThickness=""0,1,0,0"" Padding=""18,10"">
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""Auto""/>
        </Grid.ColumnDefinitions>
        <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
          <Ellipse x:Name=""EllStatusDot"" Width=""8"" Height=""8"" Fill=""#22C55E"" Margin=""0,0,8,0""/>
          <TextBlock x:Name=""TxtStatus"" Text=""Bereit"" Foreground=""#9A9AB0"" FontSize=""12"" VerticalAlignment=""Center""/>
        </StackPanel>
        <StackPanel Grid.Column=""1"" Orientation=""Horizontal"">
          <Button x:Name=""BtnDefaults"" Tag=""i18n:footer.defaults"" Content=""↺ Standardwerte"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" MinWidth=""125""/>
          <Button x:Name=""BtnCancel"" Tag=""i18n:footer.close"" Content=""Schließen"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
          <Button x:Name=""BtnSave"" Tag=""i18n:footer.save"" Content=""💾 Speichern"" Style=""{StaticResource PrimaryButton}"" MinWidth=""125""/>
        </StackPanel>
      </Grid>
    </Border>

    <!-- CONTENT -->
    <Grid Margin=""18,16"">
      <!-- TAB 1: PROVIDER & API -->
      <Grid x:Name=""TabPanel0"" Visibility=""Visible"">
        <Grid.RowDefinitions>
          <RowDefinition Height=""Auto""/>
          <RowDefinition Height=""12""/>
          <RowDefinition Height=""*""/>
        </Grid.RowDefinitions>

        <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
          <StackPanel Orientation=""Horizontal"">
            <Button x:Name=""Tab1SubBtn0"" Tag=""i18n:sub.general"" Content=""⚙️ Allgemein"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0"" Padding=""14,6""/>
            <Button x:Name=""Tab1SubBtn1"" Tag=""i18n:sub.advanced"" Content=""🔧 Erweitert (Variablen)"" Style=""{StaticResource DarkButton}"" Padding=""14,6""/>
          </StackPanel>
        </Border>

        <!-- TAB 1 SUBMENÜ 0: ALLGEMEIN -->
        <Grid x:Name=""Tab1SubPanel0"" Grid.Row=""2"" Visibility=""Visible"">
        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""16""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <ScrollViewer VerticalScrollBarVisibility=""Auto"">
            <StackPanel Margin=""0,0,4,0"">
              <TextBlock Tag=""i18n:t1.providerCard"" Text=""🧠 AI-PROVIDER &amp; MODELL"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <CheckBox x:Name=""ChkEnabled"" Tag=""i18n:t1.enableAi"" Content=""AI Chat (!ai) aktivieren"" Margin=""0,0,0,10""/>

              <TextBlock Tag=""i18n:t1.provider"" Text=""Provider"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
              <ComboBox x:Name=""CmbProvider"" Style=""{StaticResource DarkComboBox}"" Margin=""0,0,0,10""/>

              <TextBlock Tag=""i18n:t1.model"" Text=""Modell (leer = Provider-Standard)"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
              <TextBox x:Name=""TxtModel"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" Margin=""0,0,0,10""/>

              <TextBlock Tag=""i18n:t1.fallbackModel"" Text=""Fallback-Modell (optional bei Rate-Limit)"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
              <TextBox x:Name=""TxtFallbackModel"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" Margin=""0,0,0,10""/>

              <TextBlock Tag=""i18n:t1.apiUrl"" Text=""Custom API-URL (optional / Ollama / OpenAI-kompatibel)"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
              <TextBox x:Name=""TxtApiUrl"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" Margin=""0,0,0,8""/>
              <CheckBox x:Name=""ChkLocalHttp"" Tag=""i18n:t1.localHttp"" Content=""Lokales HTTP (localhost / Ollama) ohne HTTPS erlauben"" Margin=""0,0,0,12""/>

              <TextBlock Tag=""i18n:t1.apiKeyHint"" Text=""🔑 API-Key (gespeichert in data\api_key.txt — NICHT in settings.json!)"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                <TextBox x:Name=""TxtApiKey"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas""/>
                <Button x:Name=""BtnToggleKey"" Grid.Column=""2"" Content=""👁"" Style=""{StaticResource DarkButton}"" Padding=""9,5""/>
                <Button x:Name=""BtnSaveKey"" Grid.Column=""4"" Tag=""i18n:t1.saveKey"" Content=""💾 Key"" Style=""{StaticResource GreenButton}"" Padding=""10,5""/>
              </Grid>
            </StackPanel>
          </ScrollViewer>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Tag=""i18n:t1.promptCard"" Text=""💬 SYSTEM-PROMPT &amp; PARAMETER"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <TextBlock Tag=""i18n:t1.promptHint"" Text=""System-Prompt (Persönlichkeit &amp; Regeln für die KI)"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
            <Grid Margin=""0,0,0,6"">
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""6""/>
                <ColumnDefinition Width=""Auto""/>
                <ColumnDefinition Width=""6""/>
                <ColumnDefinition Width=""Auto""/>
              </Grid.ColumnDefinitions>
              <TextBox x:Name=""TxtPromptVarSearch"" Grid.Column=""0"" Tag=""tip:t1.promptSearchTip"" Style=""{StaticResource DarkTextBox}"" ToolTip=""Streamer.bot-Variable suchen (z. B. user, game, counter)...""/>
              <Button x:Name=""BtnTogglePromptVars"" Grid.Column=""2"" Tag=""i18n:t1.varsBtn"" Content=""📌 Variablen"" Style=""{StaticResource DarkButton}"" Padding=""8,4""/>
              <Button x:Name=""BtnInsertPromptVar"" Grid.Column=""4"" Tag=""i18n:t1.insertBtn"" Content=""+ Einfügen"" Style=""{StaticResource PrimaryButton}"" Padding=""9,4""/>
            </Grid>
            <ListBox x:Name=""LstPromptVars"" Tag=""tip:t1.varsListTip"" Height=""108"" Visibility=""Collapsed"" Background=""#16161F"" BorderBrush=""#30303E"" Foreground=""#E2E2F0"" FontFamily=""Consolas"" FontSize=""11"" Margin=""0,0,0,8"" ToolTip=""Doppelklick oder '+ Einfügen' fügt die Variable an der Cursor-Position ein""/>
            <TextBox x:Name=""TxtSystemPrompt"" Style=""{StaticResource DarkTextBox}"" AcceptsReturn=""True"" TextWrapping=""Wrap"" Height=""125"" VerticalContentAlignment=""Top"" Margin=""0,0,0,4""/>
            <TextBlock Tag=""i18n:t1.placeholdersHint"" Text=""Platzhalter: %arg% (Argumente) · ~globalVar~ (Global) · %user:varName% (User-Variable)"" Style=""{StaticResource HintStyle}"" FontSize=""10.5"" Margin=""0,0,0,10""/>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""90""/><ColumnDefinition Width=""14""/><ColumnDefinition Width=""*""/><ColumnDefinition Width=""90""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t1.temp"" Text=""Temperatur (0.0–2.0)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtTemp"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
              <TextBlock Grid.Column=""3"" Tag=""i18n:t1.maxTokens"" Text=""Max. Tokens"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtMaxTokens"" Grid.Column=""4"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""90""/><ColumnDefinition Width=""14""/><ColumnDefinition Width=""*""/><ColumnDefinition Width=""90""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t1.thinking"" Text=""Gemini Thinking (-1=Auto)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtThinking"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
              <TextBlock Grid.Column=""3"" Tag=""i18n:t1.timeout"" Text=""Timeout (5–60s)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtTimeout"" Grid.Column=""4"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
          </StackPanel>
        </Border>
      </Grid>
        <!-- TAB 1 SUBMENÜ 1: ERWEITERT (LIVE-VARIABLEN-EDITOR) -->
        <Grid x:Name=""Tab1SubPanel1"" Grid.Row=""2"" Visibility=""Collapsed"">
          <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""10""/>
            <RowDefinition Height=""*""/>
          </Grid.RowDefinitions>

          <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""185""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""8""/>
                <ColumnDefinition Width=""Auto""/>
              </Grid.ColumnDefinitions>
              <ComboBox x:Name=""CmbVarCat"" Grid.Column=""0"" Style=""{StaticResource DarkComboBox}""/>
              <TextBox x:Name=""TxtVarSearch"" Grid.Column=""2"" Tag=""tip:var.searchTip"" Style=""{StaticResource DarkTextBox}"" ToolTip=""Nach Variablenname oder Beschreibung filtern""/>
              <Button x:Name=""BtnVarReload"" Grid.Column=""4"" Tag=""i18n:var.reload"" Content=""🔄 Live laden"" Style=""{StaticResource PrimaryButton}"" Padding=""12,5""/>
            </Grid>
          </Border>

          <Grid Grid.Row=""2"">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width=""*""/>
              <ColumnDefinition Width=""14""/>
              <ColumnDefinition Width=""380""/>
            </Grid.ColumnDefinitions>

            <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""True"">
                <TextBlock DockPanel.Dock=""Top"" Tag=""i18n:var.listTitle"" Text=""📋 STREAMER.BOT GLOBAL VARIABLES (LIVE)"" Style=""{StaticResource CardTitleStyle}""/>
                <ListBox x:Name=""ListPluginVars"" Background=""#16161D"" BorderBrush=""#323242"" Foreground=""#ECECF4"" FontFamily=""Consolas"" FontSize=""12""/>
              </DockPanel>
            </Border>

            <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"" Padding=""12,10"">
              <DockPanel LastChildFill=""False"">
                <StackPanel DockPanel.Dock=""Top"">
                  <TextBlock Tag=""i18n:var.editTitle"" Text=""✏️ WERT KORRIGIEREN / LIVE SETZEN"" Style=""{StaticResource CardTitleStyle}""/>
                  <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,10""/>

                  <TextBlock x:Name=""TxtVarSelKey"" Text=""—"" FontFamily=""Consolas"" FontSize=""13.5"" FontWeight=""Bold"" Foreground=""#C49BFF""/>
                  <TextBlock x:Name=""TxtVarSelDesc"" Tag=""i18n:var.selectHint"" Text=""Wähle links eine Variable aus."" Style=""{StaticResource HintStyle}"" Margin=""0,2,0,10""/>

                  <!-- INT / LONG EDITOR -->
                  <StackPanel x:Name=""PnlVarEditInt"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Tag=""i18n:var.intLabel"" Text=""Ganzzahl-Wert:"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarIntVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" FontSize=""13""/>
                    <WrapPanel Margin=""0,6,0,0"">
                      <Button x:Name=""BtnVarMinus10"" Content=""-10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarMinus1"" Content=""-1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus1"" Content=""+1"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarPlus10"" Content=""+10"" Style=""{StaticResource DarkButton}"" Padding=""8,3"" Margin=""0,0,5,0""/>
                      <Button x:Name=""BtnVarZero"" Content=""= 0"" Style=""{StaticResource DarkButton}"" Padding=""8,3""/>
                    </WrapPanel>
                  </StackPanel>

                  <!-- BOOL EDITOR -->
                  <StackPanel x:Name=""PnlVarEditBool"" Visibility=""Collapsed"" Margin=""0,0,0,10"">
                    <TextBlock Tag=""i18n:var.boolLabel"" Text=""Status (Boolean):"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                      <Button x:Name=""BtnVarBoolTrue"" Grid.Column=""0"" Content=""🟢 true"" Style=""{StaticResource GreenButton}"" Padding=""8,6""/>
                      <Button x:Name=""BtnVarBoolFalse"" Grid.Column=""2"" Content=""🔴 false"" Style=""{StaticResource DangerButton}"" Padding=""8,6""/>
                    </Grid>
                  </StackPanel>

                  <!-- STRING EDITOR -->
                  <StackPanel x:Name=""PnlVarEditStr"" Visibility=""Visible"" Margin=""0,0,0,10"">
                    <TextBlock Tag=""i18n:var.strLabel"" Text=""Text-Wert:"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,4""/>
                    <TextBox x:Name=""TxtVarStrVal"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" AcceptsReturn=""True"" TextWrapping=""Wrap"" Height=""66"" VerticalContentAlignment=""Top""/>
                  </StackPanel>

                  <Grid Margin=""0,2,0,0"">
                    <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                    <Button x:Name=""BtnVarApply"" Grid.Column=""0"" Tag=""i18n:var.apply"" Content=""✅ Live setzen"" Style=""{StaticResource GreenButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarReset"" Grid.Column=""2"" Tag=""i18n:var.reset"" Content=""↺ Standard"" Style=""{StaticResource DarkButton}"" Padding=""10,6""/>
                    <Button x:Name=""BtnVarUnset"" Grid.Column=""4"" Tag=""tip:var.unsetTip"" Content=""🗑️"" Style=""{StaticResource DangerButton}"" Padding=""10,6"" ToolTip=""Variable in Streamer.bot löschen (Unset)""/>
                  </Grid>
                </StackPanel>

                <!-- FREIE VARIABLE -->
                <Border DockPanel.Dock=""Bottom"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1"" CornerRadius=""6"" Padding=""10,8"">
                  <StackPanel>
                    <TextBlock Tag=""i18n:var.customTitle"" Text=""➕ Freie Global-Variable setzen"" FontWeight=""Bold"" FontSize=""11.5"" Foreground=""#C4C4DC"" Margin=""0,0,0,6""/>
                    <Grid Margin=""0,0,0,6"">
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""82""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarKey"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas"" ToolTip=""Variablenname (z. B. sbot_ai_chat_custom)""/>
                      <ComboBox x:Name=""CmbCustomVarType"" Grid.Column=""2"" Style=""{StaticResource DarkComboBox}""/>
                    </Grid>
                    <Grid>
                      <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""6""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                      <TextBox x:Name=""TxtCustomVarVal"" Grid.Column=""0"" Style=""{StaticResource DarkTextBox}"" FontFamily=""Consolas""/>
                      <Button x:Name=""BtnCustomVarApply"" Grid.Column=""2"" Tag=""i18n:var.customSet"" Content=""Setzen"" Style=""{StaticResource PrimaryButton}"" Padding=""10,4""/>
                    </Grid>
                  </StackPanel>
                </Border>
              </DockPanel>
            </Border>
          </Grid>
        </Grid>
      </Grid>

      <!-- TAB 2: SCHUTZ & CHAT -->
      <Grid x:Name=""TabPanel1"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""16""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Tag=""i18n:t2.guardCard"" Text=""🛡️ KOSTENSCHUTZ, COOLDOWNS &amp; ROLLEN"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <TextBlock Tag=""i18n:t2.roles"" Text=""Erlaubte Rollen"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
            <ComboBox x:Name=""CmbAllowedRoles"" Style=""{StaticResource DarkComboBox}"" Margin=""0,0,0,12""/>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.dailyLimit"" Text=""Tageslimit Anfragen (0 = unbegrenzt)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtMaxDaily"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.globalCd"" Text=""Globaler Cooldown (Sekunden)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtGlobalCd"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.userCd"" Text=""User-Cooldown (Sekunden)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtUserCd"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <Grid Margin=""0,0,0,12""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.maxPrompt"" Text=""Max. Prompt-Länge (Zeichen)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtMaxPrompt"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <CheckBox x:Name=""ChkModBypass"" Tag=""i18n:t2.modBypass"" Content=""Moderatoren &amp; Broadcaster umgehen Cooldowns""/>
          </StackPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Tag=""i18n:t2.memCard"" Text=""🧠 GEDÄCHTNIS &amp; CHAT-AUSGABE"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

            <TextBlock Tag=""i18n:t2.memMode"" Text=""Memory-Modus"" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,3""/>
            <ComboBox x:Name=""CmbMemoryMode"" Style=""{StaticResource DarkComboBox}"" Margin=""0,0,0,12""/>

            <Grid Margin=""0,0,0,10""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.memTurns"" Text=""Gespeicherte Gesprächsrunden (Turns)"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtMemoryTurns"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <Grid Margin=""0,0,0,12""><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""100""/></Grid.ColumnDefinitions>
              <TextBlock Tag=""i18n:t2.maxChatMsgs"" Text=""Max. Chat-Nachrichten pro Antwort"" VerticalAlignment=""Center""/>
              <TextBox x:Name=""TxtMaxChatMsgs"" Grid.Column=""1"" Style=""{StaticResource DarkTextBox}"" TextAlignment=""Right""/>
            </Grid>
            <CheckBox x:Name=""ChkMentionUser"" Tag=""i18n:t2.mentionUser"" Content=""User in Antwort erwähnen (@user)"" Margin=""0,0,0,8""/>
            <CheckBox x:Name=""ChkStripMd"" Tag=""i18n:t2.stripMd"" Content=""Markdown-Formatierung aus Antworten entfernen""/>
          </StackPanel>
        </Border>
      </Grid>

      <!-- TAB 3: SPRACHE & TEXTE -->
      <Grid x:Name=""TabPanel2"" Visibility=""Collapsed"">
        <Grid.RowDefinitions><RowDefinition Height=""Auto""/><RowDefinition Height=""12""/><RowDefinition Height=""*""/></Grid.RowDefinitions>
        <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""14,10"">
          <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"">
            <TextBlock Tag=""i18n:t3.activeLang"" Text=""🌐 Aktive Sprache:"" VerticalAlignment=""Center"" FontWeight=""SemiBold"" Margin=""0,0,10,0""/>
            <ComboBox x:Name=""CmbLang"" Width=""170"" Style=""{StaticResource DarkComboBox}""/>
            <Button x:Name=""BtnLoadTemplate"" Tag=""i18n:t3.loadTemplate"" Content=""📋 Vorlage in Custom übernehmen"" Style=""{StaticResource DarkButton}"" Margin=""12,0,8,0""/>
            <Button x:Name=""BtnResetTexts"" Tag=""i18n:t3.resetTexts"" Content=""↺ Zurücksetzen"" Style=""{StaticResource DarkButton}""/>
          </StackPanel>
        </Border>
        <Grid Grid.Row=""2"">
          <Grid.ColumnDefinitions><ColumnDefinition Width=""300""/><ColumnDefinition Width=""14""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
          <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"" Padding=""10"">
            <ListBox x:Name=""ListMsgs"" Background=""#16161D"" BorderBrush=""#323242"" Foreground=""#ECECF4"" FontFamily=""Consolas"" FontSize=""11.5""/>
          </Border>
          <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
            <StackPanel>
              <TextBlock x:Name=""LblEditKey"" Text=""aiChatMsgUsage"" FontFamily=""Consolas"" FontWeight=""Bold"" Foreground=""#C49BFF"" Margin=""0,0,0,8""/>
              <TextBox x:Name=""TxtMsgEditor"" Style=""{StaticResource DarkTextBox}"" AcceptsReturn=""True"" TextWrapping=""Wrap"" Height=""90"" VerticalContentAlignment=""Top"" Margin=""0,0,0,10""/>
              <WrapPanel x:Name=""PnlTokens"" Margin=""0,0,0,10""/>
              <Border Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1"" CornerRadius=""6"" Padding=""10,8"">
                <TextBlock x:Name=""TxtChatPreview"" Foreground=""#DCDCEB"" TextWrapping=""Wrap"" FontSize=""12""/>
              </Border>
            </StackPanel>
          </Border>
        </Grid>
      </Grid>

      <!-- TAB 4: UPDATE & KANAL (CANONICAL 2-COLUMN STANDARD) -->
      <Grid x:Name=""TabPanel3"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""16""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <StackPanel>
            <TextBlock Tag=""i18n:t4.channelCard"" Text=""📡 UPDATE-KANAL &amp; AUTOMATIK"" Style=""{StaticResource CardTitleStyle}""/>
            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>
            <Border x:Name=""BdChanStable"" Background=""#17171E"" BorderBrush=""#323242"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,10"">
              <StackPanel>
                <RadioButton x:Name=""RbChanStable"" Tag=""i18n:t4.stable"" GroupName=""UpdChan"" Content=""📦 Stable (GitHub-Releases)"" FontWeight=""SemiBold""/>
                <TextBlock Tag=""i18n:t4.stableDesc"" Text=""Stabile Releases von main."" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>
            <Border x:Name=""BdChanDev"" Background=""#17171E"" BorderBrush=""#9146FF"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
              <StackPanel>
                <RadioButton x:Name=""RbChanDev"" Tag=""i18n:t4.dev"" GroupName=""UpdChan"" Content=""🧪 Dev / Beta (dev-Branch)"" FontWeight=""SemiBold""/>
                <TextBlock Tag=""i18n:t4.devDesc"" Text=""Neueste Builds direkt vom dev-Branch."" Style=""{StaticResource HintStyle}"" Margin=""24,4,0,0""/>
              </StackPanel>
            </Border>
            <CheckBox x:Name=""ChkAutoUpd"" Tag=""i18n:t4.autoUpd"" Content=""Automatisch auf Updates prüfen (alle 24h)"" Margin=""0,0,0,10""/>
            <CheckBox x:Name=""ChkNotifyChat"" Tag=""i18n:t4.notifyChat"" Content=""Bei neuem Update im Twitch-Chat benachrichtigen"" Margin=""0,0,0,14""/>

            <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>
            <TextBlock Tag=""i18n:t4.tokenCard"" Text=""🔑 GITHUB-TOKEN (OPTIONAL, DPAPI-VERSCHLÜSSELT)"" Style=""{StaticResource CardTitleStyle}""/>
            <TextBlock x:Name=""TxtTokenStatus"" Text=""Status: wird geprüft..."" Style=""{StaticResource HintStyle}"" Margin=""0,0,0,6""/>
            <PasswordBox x:Name=""PwdGitHubToken"" Background=""#17171E"" Foreground=""#F0F0F8"" BorderBrush=""#3A3A4C"" BorderThickness=""1"" Padding=""8,5"" CaretBrush=""#F0F0F8"" Margin=""0,0,0,8""/>
            <Grid>
              <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""8""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
              <Button x:Name=""BtnSaveToken"" Grid.Column=""0"" Tag=""i18n:t4.saveToken"" Content=""🔒 Token verschlüsselt speichern"" Style=""{StaticResource DarkButton}""/>
              <Button x:Name=""BtnClearToken"" Grid.Column=""2"" Tag=""i18n:t4.clearToken"" Content=""🗑️ Entfernen"" Style=""{StaticResource DangerButton}""/>
            </Grid>
          </StackPanel>
        </Border>
        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Tag=""i18n:t4.ctrlCard"" Text=""🚀 UPDATE-STEUERUNG"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>
              <Border x:Name=""BdUpdBanner"" Background=""#2E2414"" BorderBrush=""#F59E0B"" BorderThickness=""1.5"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,12"">
                <StackPanel>
                  <TextBlock Tag=""i18n:t4.installedVer"" Text=""Installierte Version:"" Style=""{StaticResource HintStyle}""/>
                  <TextBlock x:Name=""TxtUpdBannerVer"" Text=""v1.1.0-dev (DEV)"" FontSize=""15"" FontWeight=""Bold"" Foreground=""#FCD34D"" Margin=""0,2,0,4""/>
                  <TextBlock x:Name=""TxtUpdBannerRemote"" Text=""Remote-Version: wird geprüft..."" Foreground=""#FCD34D"" FontSize=""12"" Margin=""0,0,0,2""/>
                  <TextBlock x:Name=""TxtUpdResult"" Text=""Automatischer Abgleich mit GitHub läuft..."" Foreground=""#FDE68A"" FontSize=""12"" TextWrapping=""Wrap""/>
                </StackPanel>
              </Border>
              <Button x:Name=""BtnCheckUpd"" Tag=""i18n:t4.checkUpd"" Content=""🔍 Jetzt auf Updates prüfen"" Style=""{StaticResource DarkButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnDlUpd"" Tag=""i18n:t4.dlUpd"" Content=""⬇️ Update herunterladen (update.sb)"" Style=""{StaticResource PrimaryButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnRollback"" Tag=""i18n:t4.rollback"" Content=""⏪ Rollback auf letztes Stable-Release"" Style=""{StaticResource AmberButton}"" Margin=""0,0,0,8""/>
              <Button x:Name=""BtnOpenUpdDir"" Tag=""i18n:t4.openUpdDir"" Content=""📂 Update-Ordner öffnen"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>
            <TextBlock DockPanel.Dock=""Bottom"" Tag=""i18n:t4.pathHint"" Text=""Ablage: plugins\sbot_ai_chat\updates\&lt;ver|dev-sha&gt;\update.sb"" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 5: SYSTEM & STATUS -->
      <Grid x:Name=""TabPanel4"" Visibility=""Collapsed"">
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width=""*""/>
          <ColumnDefinition Width=""16""/>
          <ColumnDefinition Width=""*""/>
        </Grid.ColumnDefinitions>

        <Border Grid.Column=""0"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <DockPanel Margin=""0,0,0,8"">
                <TextBlock Tag=""i18n:t5.liveCard"" Text=""📡 LIVE-STATUS &amp; WARTUNG (1s AUTO-REFRESH)"" Foreground=""#D7C2FF"" FontWeight=""Bold"" FontSize=""12.5"" VerticalAlignment=""Center""/>
                <StackPanel DockPanel.Dock=""Right"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"">
                  <Ellipse x:Name=""EllLiveDot"" Width=""8"" Height=""8"" Fill=""#22C55E"" Margin=""0,0,6,0""/>
                  <TextBlock x:Name=""TxtLiveBadge"" Text=""BEREIT"" Foreground=""#4ADE80"" FontSize=""11.5"" FontWeight=""Bold""/>
                </StackPanel>
              </DockPanel>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <TextBlock x:Name=""TxtLiveBox"" Foreground=""#E8E8F4"" FontSize=""12.5"" TextWrapping=""Wrap"" LineHeight=""20""/>
              </Border>

              <Grid Margin=""0,0,0,9"">
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/> <ColumnDefinition Width=""10""/> <ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnClearMemory"" Grid.Column=""0"" Tag=""i18n:t5.clearMem"" Content=""🧹 AI-Verlauf löschen"" Style=""{StaticResource AmberButton}""/>
                <Button x:Name=""BtnResetDaily"" Grid.Column=""2"" Tag=""i18n:t5.resetDaily"" Content=""🔄 Tageslimit zurücksetzen"" Style=""{StaticResource DarkButton}""/>
              </Grid>
              <Button x:Name=""BtnReloadSettings"" Tag=""i18n:t5.reloadSettings"" Content=""🔄 settings.json von Disk neu laden"" Style=""{StaticResource DarkButton}"" Margin=""0,0,0,9""/>
              <Button x:Name=""BtnOpenGitHub"" Tag=""i18n:t5.openGithub"" Content=""🌐 GitHub-Repository öffnen"" Style=""{StaticResource DarkButton}""/>
            </StackPanel>

            <TextBlock DockPanel.Dock=""Bottom"" Tag=""i18n:t5.saveNote"" Text=""Hinweis: Änderungen werden nach Klick auf „Speichern“ sofort von allen laufenden Actions übernommen."" Style=""{StaticResource HintStyle}""/>
          </DockPanel>
        </Border>

        <Border Grid.Column=""2"" Style=""{StaticResource CardStyle}"">
          <DockPanel LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Top"">
              <TextBlock Tag=""i18n:t5.diagCard"" Text=""🛠️ DIAGNOSE, DEBUG &amp; ABLAGE"" Style=""{StaticResource CardTitleStyle}""/>
              <Border Height=""1"" Background=""#30303E"" Margin=""0,0,0,12""/>

              <CheckBox x:Name=""ChkDebug"" Tag=""i18n:t5.debugChk"" Content=""Erweitertes Debug-Logging im Streamer.bot-Log aktivieren"" Margin=""0,0,0,14""/>

              <Border Background=""#17171E"" BorderBrush=""#3E3E54"" BorderThickness=""1"" CornerRadius=""6"" Padding=""12,10"" Margin=""0,0,0,14"">
                <TextBlock Tag=""i18n:t5.storageInfo"" Text=""💾 Einheitliche Plugin-Ablagestruktur:&#10;• settings.json: plugins\sbot_ai_chat\data\settings.json&#10;• Auto-Backups: plugins\sbot_ai_chat\data\backups\ (letzte 10)&#10;• AI API-Key: plugins\sbot_ai_chat\data\api_key.txt&#10;• GitHub Token: plugins\sbot_ai_chat\data\github_token.txt&#10;• Updates: plugins\sbot_ai_chat\updates\&lt;ver|dev-sha&gt;\"" Style=""{StaticResource HintStyle}"" LineHeight=""18""/>
              </Border>
            </StackPanel>

            <StackPanel DockPanel.Dock=""Bottom"">
              <Grid Margin=""0,0,0,8"">
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/> <ColumnDefinition Width=""10""/> <ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenPluginDir"" Grid.Column=""0"" Tag=""i18n:t5.openPluginDir"" Content=""📂 Plugin-Ordner"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnOpenDataDir"" Grid.Column=""2"" Tag=""i18n:t5.openDataDir"" Content=""📁 Data-Ordner"" Style=""{StaticResource DarkButton}""/>
              </Grid>
              <Grid>
                <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/> <ColumnDefinition Width=""10""/> <ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                <Button x:Name=""BtnOpenBackupsDir"" Grid.Column=""0"" Tag=""i18n:t5.openBackupsDir"" Content=""🗂️ Backups-Ordner"" Style=""{StaticResource DarkButton}""/>
                <Button x:Name=""BtnMigrateLegacy"" Grid.Column=""2"" Tag=""i18n:t5.migrateLegacy"" Content=""📋 Legacy-Migration"" Style=""{StaticResource AmberButton}""/>
              </Grid>
            </StackPanel>
          </DockPanel>
        </Border>
      </Grid>

      <!-- TAB 6: CHANGELOG -->
      <Grid x:Name=""TabPanel5"" Visibility=""Collapsed"">
        <Grid.RowDefinitions><RowDefinition Height=""Auto""/><RowDefinition Height=""12""/><RowDefinition Height=""*""/></Grid.RowDefinitions>
        <Border Grid.Row=""0"" Style=""{StaticResource CardStyle}"" Padding=""12,8"">
          <DockPanel>
            <StackPanel Orientation=""Horizontal"">
              <Button x:Name=""BtnLogDev"" Tag=""i18n:t6.devCommits"" Content=""🧪 Dev-Commits"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
              <Button x:Name=""BtnLogStable"" Tag=""i18n:t6.releases"" Content=""📦 Releases"" Style=""{StaticResource DarkButton}"" Margin=""0,0,12,0""/>
              <TextBlock x:Name=""TxtChangelogMeta"" Tag=""i18n:t6.clickRefresh"" Text=""Klicke auf Aktualisieren..."" Style=""{StaticResource HintStyle}"" VerticalAlignment=""Center""/>
            </StackPanel>
            <StackPanel DockPanel.Dock=""Right"" Orientation=""Horizontal"" HorizontalAlignment=""Right"">
              <Button x:Name=""BtnLogRefresh"" Tag=""i18n:t6.refresh"" Content=""🔄 Aktualisieren"" Style=""{StaticResource DarkButton}"" Margin=""0,0,8,0""/>
              <Button x:Name=""BtnLogOpenGitHub"" Content=""↗ GitHub"" Style=""{StaticResource PrimaryButton}""/>
            </StackPanel>
          </DockPanel>
        </Border>
        <Border Grid.Row=""2"" Style=""{StaticResource CardStyle}"" Padding=""12"">
          <ScrollViewer VerticalScrollBarVisibility=""Auto"">
            <StackPanel x:Name=""PnlChangelogList""/>
          </ScrollViewer>
        </Border>
      </Grid>
    </Grid>
  </DockPanel>
</Window>";
    }

    private Window BuildSettingsWindow()
    {
        Window win = (Window)XamlReader.Parse(BuildSettingsXaml());
        win.Icon = CreateAiWindowIcon();
        win.SourceInitialized += delegate
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                int dark = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            }
            catch { }
        };

        Func<byte, byte, byte, SolidColorBrush> brush = delegate (byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        };

        AiPluginSettings working = LoadSettingsFromDiskCached().Clone();
        bool isWindowClosed = false;
        win.Closed += delegate { isWindowClosed = true; };

        var txtVerBadge = (TextBlock)win.FindName("TxtVerBadge");
        var bdChanBadge = (Border)win.FindName("BdChanBadge");
        var txtChanBadge = (TextBlock)win.FindName("TxtChanBadge");
        var ellStatusDot = (System.Windows.Shapes.Ellipse)win.FindName("EllStatusDot");
        var txtStatus = (TextBlock)win.FindName("TxtStatus");
        var btnDefaults = (Button)win.FindName("BtnDefaults");
        var btnCancel = (Button)win.FindName("BtnCancel");
        var btnSave = (Button)win.FindName("BtnSave");

        Action<string, SolidColorBrush> setStatus = delegate (string text, SolidColorBrush dotColor)
        {
            if (txtStatus != null) txtStatus.Text = text ?? "";
            if (ellStatusDot != null && dotColor != null) ellStatusDot.Fill = dotColor;
        };

        var navBtns = new Button[] {
            (Button)win.FindName("NavBtn0"), (Button)win.FindName("NavBtn1"), (Button)win.FindName("NavBtn2"),
            (Button)win.FindName("NavBtn3"), (Button)win.FindName("NavBtn4"), (Button)win.FindName("NavBtn5")
        };
        var tabPanels = new UIElement[] {
            (UIElement)win.FindName("TabPanel0"), (UIElement)win.FindName("TabPanel1"), (UIElement)win.FindName("TabPanel2"),
            (UIElement)win.FindName("TabPanel3"), (UIElement)win.FindName("TabPanel4"), (UIElement)win.FindName("TabPanel5")
        };

        // Tab 1
        var chkEnabled = (CheckBox)win.FindName("ChkEnabled");
        var cmbProvider = (ComboBox)win.FindName("CmbProvider");
        var txtModel = (TextBox)win.FindName("TxtModel");
        var txtFallbackModel = (TextBox)win.FindName("TxtFallbackModel");
        var txtApiUrl = (TextBox)win.FindName("TxtApiUrl");
        var chkLocalHttp = (CheckBox)win.FindName("ChkLocalHttp");
        var txtApiKey = (TextBox)win.FindName("TxtApiKey");
        var btnToggleKey = (Button)win.FindName("BtnToggleKey");
        var btnSaveKey = (Button)win.FindName("BtnSaveKey");
        var txtPromptVarSearch = (TextBox)win.FindName("TxtPromptVarSearch");
        var btnTogglePromptVars = (Button)win.FindName("BtnTogglePromptVars");
        var btnInsertPromptVar = (Button)win.FindName("BtnInsertPromptVar");
        var lstPromptVars = (ListBox)win.FindName("LstPromptVars");
        var txtSystemPrompt = (TextBox)win.FindName("TxtSystemPrompt");
        var txtTemp = (TextBox)win.FindName("TxtTemp");
        var txtMaxTokens = (TextBox)win.FindName("TxtMaxTokens");
        var txtThinking = (TextBox)win.FindName("TxtThinking");
        var txtTimeout = (TextBox)win.FindName("TxtTimeout");

        List<PromptVarEntry> allPromptVars = CollectAvailablePromptVariables();
        List<PromptVarEntry> filteredPromptVars = new List<PromptVarEntry>();
        Action refreshPromptVarList = delegate
        {
            string query = (txtPromptVarSearch.Text ?? "").Trim();
            lstPromptVars.Items.Clear();
            filteredPromptVars.Clear();
            bool hasExactUserVar = false;
            string cleanUserQuery = query;
            if (cleanUserQuery.StartsWith("user:", StringComparison.OrdinalIgnoreCase))
                cleanUserQuery = cleanUserQuery.Substring(5);
            cleanUserQuery = cleanUserQuery.Trim('%', '~', ' ');
            string customUserToken = "%user:" + cleanUserQuery + "%";

            for (int i = 0; i < allPromptVars.Count; i++)
            {
                PromptVarEntry entry = allPromptVars[i];
                if (string.IsNullOrEmpty(query) ||
                    entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.InsertToken.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    entry.Preview.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    filteredPromptVars.Add(entry);
                    lstPromptVars.Items.Add(entry.DisplayText);
                    if (string.Equals(entry.InsertToken, customUserToken, StringComparison.OrdinalIgnoreCase))
                        hasExactUserVar = true;
                }
            }
            if (!string.IsNullOrEmpty(cleanUserQuery) &&
                !hasExactUserVar &&
                !IsSensitiveVariableName(cleanUserQuery) &&
                Regex.IsMatch(cleanUserQuery, @"^[A-Za-z0-9_.\-]+$"))
            {
                var customEntry = new PromptVarEntry
                {
                    Name = cleanUserQuery,
                    InsertToken = customUserToken,
                    Source = "User",
                    Description = "Eigene User-Variable des Chatters",
                    Preview = "",
                    DisplayText = "[User] " + customUserToken + "  —  Eigene User-Variable des Chatters"
                };
                filteredPromptVars.Add(customEntry);
                lstPromptVars.Items.Add(customEntry.DisplayText);
            }
            if (lstPromptVars.Items.Count > 0 && lstPromptVars.SelectedIndex < 0)
                lstPromptVars.SelectedIndex = 0;
        };
        Action insertSelectedPromptVar = delegate
        {
            int idx = lstPromptVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPromptVars.Count)
            {
                if (filteredPromptVars.Count > 0) idx = 0;
                else return;
            }
            string token = filteredPromptVars[idx].InsertToken;
            string current = txtSystemPrompt.Text ?? "";
            int pos = txtSystemPrompt.CaretIndex;
            if (pos < 0 || pos > current.Length) pos = current.Length;
            txtSystemPrompt.Text = current.Insert(pos, token);
            txtSystemPrompt.CaretIndex = pos + token.Length;
        };
        refreshPromptVarList();
        txtPromptVarSearch.TextChanged += delegate
        {
            if (!string.IsNullOrWhiteSpace(txtPromptVarSearch.Text) && lstPromptVars.Visibility != Visibility.Visible)
                lstPromptVars.Visibility = Visibility.Visible;
            refreshPromptVarList();
        };
        btnTogglePromptVars.Click += delegate
        {
            if (lstPromptVars.Visibility == Visibility.Visible)
            {
                lstPromptVars.Visibility = Visibility.Collapsed;
            }
            else
            {
                allPromptVars = CollectAvailablePromptVariables();
                refreshPromptVarList();
                lstPromptVars.Visibility = Visibility.Visible;
            }
        };
        btnInsertPromptVar.Click += delegate { insertSelectedPromptVar(); };
        lstPromptVars.MouseDoubleClick += delegate { insertSelectedPromptVar(); };

        string[] providers = new string[] { "gemini", "openai", "anthropic", "openrouter", "groq", "ollama", "custom" };
        for (int i = 0; i < providers.Length; i++) cmbProvider.Items.Add(providers[i]);

        // Tab 2
        var cmbAllowedRoles = (ComboBox)win.FindName("CmbAllowedRoles");
        var txtMaxDaily = (TextBox)win.FindName("TxtMaxDaily");
        var txtGlobalCd = (TextBox)win.FindName("TxtGlobalCd");
        var txtUserCd = (TextBox)win.FindName("TxtUserCd");
        var txtMaxPrompt = (TextBox)win.FindName("TxtMaxPrompt");
        var chkModBypass = (CheckBox)win.FindName("ChkModBypass");
        var cmbMemoryMode = (ComboBox)win.FindName("CmbMemoryMode");
        var txtMemoryTurns = (TextBox)win.FindName("TxtMemoryTurns");
        var txtMaxChatMsgs = (TextBox)win.FindName("TxtMaxChatMsgs");
        var chkMentionUser = (CheckBox)win.FindName("ChkMentionUser");
        var chkStripMd = (CheckBox)win.FindName("ChkStripMd");

        string[] roles = new string[] { "everyone", "subscriber", "vip", "moderator", "broadcaster" };
        for (int i = 0; i < roles.Length; i++) cmbAllowedRoles.Items.Add(roles[i]);
        string[] memModes = new string[] { "channel", "user", "off" };
        for (int i = 0; i < memModes.Length; i++) cmbMemoryMode.Items.Add(memModes[i]);

        // Tab 3
        var cmbLang = (ComboBox)win.FindName("CmbLang");
        var btnLoadTemplate = (Button)win.FindName("BtnLoadTemplate");
        var btnResetTexts = (Button)win.FindName("BtnResetTexts");
        var listMsgs = (ListBox)win.FindName("ListMsgs");
        var lblEditKey = (TextBlock)win.FindName("LblEditKey");
        var txtMsgEditor = (TextBox)win.FindName("TxtMsgEditor");
        var pnlTokens = (WrapPanel)win.FindName("PnlTokens");
        var txtChatPreview = (TextBlock)win.FindName("TxtChatPreview");
        string[] langs = new string[] { "de", "en", "es", "fr", "pt-br", "tr", "nl", "pl", "custom" };
        for (int i = 0; i < langs.Length; i++) cmbLang.Items.Add(langs[i]);
        for (int i = 0; i < AiMessageKeys.Length; i++) listMsgs.Items.Add(AiMessageKeys[i]);

        // Tab 4
        var bdChanStable = (Border)win.FindName("BdChanStable");
        var bdChanDev = (Border)win.FindName("BdChanDev");
        var rbChanStable = (RadioButton)win.FindName("RbChanStable");
        var rbChanDev = (RadioButton)win.FindName("RbChanDev");
        var chkAutoUpd = (CheckBox)win.FindName("ChkAutoUpd");
        var chkNotifyChat = (CheckBox)win.FindName("ChkNotifyChat");
        var txtTokenStatus = (TextBlock)win.FindName("TxtTokenStatus");
        var pwdGitHubToken = (PasswordBox)win.FindName("PwdGitHubToken");
        var btnSaveToken = (Button)win.FindName("BtnSaveToken");
        var btnClearToken = (Button)win.FindName("BtnClearToken");
        var bdUpdBanner = (Border)win.FindName("BdUpdBanner");
        var txtUpdBannerVer = (TextBlock)win.FindName("TxtUpdBannerVer");
        var txtUpdBannerRemote = (TextBlock)win.FindName("TxtUpdBannerRemote");
        var txtUpdResult = (TextBlock)win.FindName("TxtUpdResult");
        var btnCheckUpd = (Button)win.FindName("BtnCheckUpd");
        var btnDlUpd = (Button)win.FindName("BtnDlUpd");
        var btnRollback = (Button)win.FindName("BtnRollback");
        var btnOpenUpdDir = (Button)win.FindName("BtnOpenUpdDir");

        // Tab 5
        var txtLiveBadge = (TextBlock)win.FindName("TxtLiveBadge");
        var txtLiveBox = (TextBlock)win.FindName("TxtLiveBox");
        var btnClearMemory = (Button)win.FindName("BtnClearMemory");
        var chkDebug = (CheckBox)win.FindName("ChkDebug");
        var btnResetDaily = (Button)win.FindName("BtnResetDaily");
        var btnOpenPluginDir = (Button)win.FindName("BtnOpenPluginDir");
        var btnOpenDataDir = (Button)win.FindName("BtnOpenDataDir");
        var btnOpenBackupsDir = (Button)win.FindName("BtnOpenBackupsDir");
        var btnMigrateLegacy = (Button)win.FindName("BtnMigrateLegacy");
        var btnOpenGitHub = (Button)win.FindName("BtnOpenGitHub");

        // Tab 6
        var btnLogDev = (Button)win.FindName("BtnLogDev");
        var btnLogStable = (Button)win.FindName("BtnLogStable");
        var txtChangelogMeta = (TextBlock)win.FindName("TxtChangelogMeta");
        var btnLogRefresh = (Button)win.FindName("BtnLogRefresh");
        var btnLogOpenGitHub = (Button)win.FindName("BtnLogOpenGitHub");
        var pnlChangelogList = (StackPanel)win.FindName("PnlChangelogList");

        // API Key mask toggle
        string realApiKey = ReadSecretFile(ApiKeyFileName) ?? "";
        bool showKey = false;
        Action renderApiKeyBox = delegate
        {
            txtApiKey.Text = showKey ? realApiKey : (string.IsNullOrEmpty(realApiKey) ? "" : new string('•', Math.Min(32, realApiKey.Length)));
        };
        renderApiKeyBox();
        btnToggleKey.Click += delegate
        {
            if (showKey) realApiKey = (txtApiKey.Text ?? "").Trim();
            showKey = !showKey;
            renderApiKeyBox();
        };
        btnSaveKey.Click += delegate
        {
            if (showKey) realApiKey = (txtApiKey.Text ?? "").Trim();
            else if (!string.IsNullOrEmpty(txtApiKey.Text) && txtApiKey.Text.IndexOf("•", StringComparison.Ordinal) < 0) realApiKey = txtApiKey.Text.Trim();
            if (SaveSecretFile(ApiKeyFileName, realApiKey ?? ""))
            {
                setStatus(string.IsNullOrWhiteSpace(realApiKey) ? "🗑️ API-Key entfernt." : "🔒 API-Key in data\\api_key.txt (Windows DPAPI) gespeichert.", brush(34, 197, 94));
            }
            else
            {
                setStatus("⚠️ Fehler beim Speichern des API-Keys. Details siehe Streamer.bot-Log.", brush(239, 68, 68));
            }
        };

        // GitHub Token (DPAPI)
        Action refreshTokenStatus = delegate
        {
            try
            {
                string tokenPath = Path.Combine(GetDataDirectory(), GitHubTokenFileName);
                if (File.Exists(tokenPath))
                {
                    string raw = File.ReadAllText(tokenPath, Encoding.UTF8).Trim();
                    if (raw.StartsWith(DpapiSecretPrefix, StringComparison.Ordinal))
                    {
                        txtTokenStatus.Text = "🔒 Gespeichert in data\\github_token.txt (Windows DPAPI verschlüsselt)";
                        txtTokenStatus.Foreground = brush(74, 222, 128);
                        return;
                    }
                    if (!string.IsNullOrEmpty(raw))
                    {
                        txtTokenStatus.Text = "⚠️ Klartext in data\\github_token.txt gefunden (wird beim Prüfen migriert)";
                        txtTokenStatus.Foreground = brush(252, 211, 77);
                        return;
                    }
                }
                string envTok = GetEnvironmentVariableValue(GitHubTokenEnvVar);
                if (!string.IsNullOrWhiteSpace(envTok))
                {
                    txtTokenStatus.Text = "🌐 Aktiv über Umgebungsvariable " + GitHubTokenEnvVar;
                    txtTokenStatus.Foreground = brush(134, 239, 172);
                    return;
                }
                txtTokenStatus.Text = "Kein Token hinterlegt (nur für private Repos oder höhere API-Limits nötig)";
                txtTokenStatus.Foreground = brush(154, 154, 176);
            }
            catch { }
        };
        try { ResolveGitHubToken(); } catch { }
        refreshTokenStatus();

        btnSaveToken.Click += delegate
        {
            string entered = StripControlChars(pwdGitHubToken.Password ?? "").Trim();
            if (string.IsNullOrEmpty(entered))
            {
                MessageBox.Show(win, "Bitte einen gültigen GitHub-Token eingeben (oder 'Entfernen' klicken).", "GitHub-Token", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (SaveSecretFile(GitHubTokenFileName, entered))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                setStatus("🔒 GitHub-Token DPAPI-verschlüsselt gespeichert.", brush(34, 197, 94));
            }
            else
            {
                MessageBox.Show(win, "Token konnte nicht gespeichert werden. Details siehe Streamer.bot-Log.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        btnClearToken.Click += delegate
        {
            if (SaveSecretFile(GitHubTokenFileName, ""))
            {
                pwdGitHubToken.Password = "";
                refreshTokenStatus();
                setStatus("🗑️ GitHub-Token entfernt.", brush(245, 158, 11));
            }
        };

        // Language & Tokens
        string[] tokens = new string[] { "%user%", "%role%", "%max%", "%seconds%", "%limit%", "%version%", "%status%", "%provider%", "%model%", "%currentVersion%", "%latestVersion%", "%filePath%", "%url%" };
        for (int i = 0; i < tokens.Length; i++)
        {
            string tok = tokens[i];
            var chip = new Button { Content = tok, Background = brush(46, 34, 72), Foreground = brush(215, 194, 255), BorderBrush = brush(107, 63, 160), BorderThickness = new Thickness(1), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 5, 5), FontSize = 11, FontFamily = new FontFamily("Consolas") };
            chip.Click += delegate { txtMsgEditor.Text = (txtMsgEditor.Text ?? "") + tok; };
            pnlTokens.Children.Add(chip);
        }

        string currentGuiLang = ResolveGuiLanguage(working.Language);
        Action<string> applyGuiLanguage = delegate (string selectedLang)
        {
            currentGuiLang = ResolveGuiLanguage(selectedLang);
            win.Title = UiText("win.title", currentGuiLang);
            ApplyGuiLanguageToTree(win, currentGuiLang);
        };

        bool suppressMsg = false;
        Action refreshPreview = delegate
        {
            string t = txtMsgEditor.Text ?? "";
            txtChatPreview.Text = t.Replace("%user%", "Viewer").Replace("%role%", "VIP").Replace("%max%", "300").Replace("%seconds%", "15").Replace("%limit%", "100").Replace("%version%", ScriptVersion).Replace("%currentVersion%", ScriptVersion).Replace("%latestVersion%", ScriptVersion);
        };
        Action loadSelectedMsg = delegate
        {
            if (listMsgs.SelectedItem == null) return;
            string k = listMsgs.SelectedItem.ToString();
            lblEditKey.Text = k;
            suppressMsg = true;
            string l = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : ResolveGuiLanguage(working.Language);
            string v;
            txtMsgEditor.Text = (l == "custom" && working.CustomMessages.TryGetValue(k, out v)) ? v : GetBuiltInMessageForLang(k, l == "custom" ? "en" : l);
            suppressMsg = false;
            refreshPreview();
        };
        listMsgs.SelectionChanged += delegate { loadSelectedMsg(); };
        cmbLang.SelectionChanged += delegate
        {
            string selLang = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : ResolveGuiLanguage(working.Language);
            applyGuiLanguage(selLang);
            loadSelectedMsg();
        };
        txtMsgEditor.TextChanged += delegate
        {
            if (suppressMsg || listMsgs.SelectedItem == null) return;
            string k = listMsgs.SelectedItem.ToString();
            working.CustomMessages[k] = txtMsgEditor.Text ?? "";
            if (cmbLang.SelectedItem != null && cmbLang.SelectedItem.ToString() != "custom") cmbLang.SelectedItem = "custom";
            refreshPreview();
        };
        btnLoadTemplate.Click += delegate
        {
            string srcLang = (cmbLang.SelectedItem != null && cmbLang.SelectedItem.ToString() != "custom") ? cmbLang.SelectedItem.ToString() : "en";
            for (int i = 0; i < AiMessageKeys.Length; i++) working.CustomMessages[AiMessageKeys[i]] = GetBuiltInMessageForLang(AiMessageKeys[i], srcLang);
            cmbLang.SelectedItem = "custom";
            loadSelectedMsg();
            setStatus(UiTextFmt("status.templateCopied", currentGuiLang, srcLang), brush(169, 112, 255));
        };
        btnResetTexts.Click += delegate { working.CustomMessages.Clear(); loadSelectedMsg(); setStatus(UiText("status.textsReset", currentGuiLang), brush(245, 158, 11)); };

        // Tab 4 Update Banner Glow & Channel
        Action<string> styleUpdateBanner = delegate (string state)
        {
            if (state == "ok")
            {
                bdUpdBanner.Background = brush(20, 43, 32);
                bdUpdBanner.BorderBrush = brush(34, 197, 94);
                txtUpdBannerVer.Foreground = brush(74, 222, 128);
                txtUpdBannerRemote.Foreground = brush(134, 239, 172);
                txtUpdResult.Foreground = brush(208, 245, 224);
            }
            else if (state == "outdated")
            {
                bdUpdBanner.Background = brush(46, 22, 27);
                bdUpdBanner.BorderBrush = brush(239, 68, 68);
                txtUpdBannerVer.Foreground = brush(248, 113, 113);
                txtUpdBannerRemote.Foreground = brush(252, 165, 165);
                txtUpdResult.Foreground = brush(254, 202, 202);
            }
            else
            {
                bdUpdBanner.Background = brush(46, 36, 20);
                bdUpdBanner.BorderBrush = brush(245, 158, 11);
                txtUpdBannerVer.Foreground = brush(252, 211, 77);
                txtUpdBannerRemote.Foreground = brush(252, 211, 77);
                txtUpdResult.Foreground = brush(253, 230, 138);
            }
        };
        int updateCheckSeq = 0;
        bool suppressChanCheck = false;
        Action<string, bool> runAsyncUpdateCheck = delegate (string selChan, bool showFooterStatus)
        {
            string ch = string.Equals(selChan, "dev", StringComparison.OrdinalIgnoreCase) ? "dev" : "stable";
            int mySeq = ++updateCheckSeq;
            styleUpdateBanner("unknown");
            txtUpdBannerVer.Text = "v" + ScriptVersion + " (" + ch.ToUpperInvariant() + ")";
            txtUpdBannerRemote.Text = "Remote-Version: wird geprüft...";
            txtUpdResult.Text = "Automatischer Abgleich mit GitHub läuft...";
            if (showFooterStatus) setStatus("🔍 Prüfe GitHub (" + ch + ")...", brush(245, 158, 11));
            btnCheckUpd.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool avail = false; string lbl = ""; string sum = ""; bool ok = false;
                try { ok = RunUpdateCheckCore(ch, working.Language, true, false, out avail, out lbl, out sum); }
                catch (Exception ex) { ok = false; sum = SanitizeLogText(ex.Message); }
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        if (isWindowClosed || mySeq != updateCheckSeq) return;
                        btnCheckUpd.IsEnabled = true;
                        if (!ok)
                        {
                            string errTxt = string.IsNullOrWhiteSpace(sum) ? "keine Antwort von GitHub" : SanitizeLogText(sum);
                            styleUpdateBanner("unknown");
                            txtUpdBannerRemote.Text = "Remote-Version: unbekannt";
                            txtUpdResult.Text = "Status unbekannt (" + errTxt + ")";
                            if (showFooterStatus) setStatus("⚠️ Update-Prüfung fehlgeschlagen.", brush(245, 158, 11));
                        }
                        else
                        {
                            string rawRemote = (lbl ?? "").Trim();
                            string remoteText = string.IsNullOrEmpty(rawRemote)
                                ? "unbekannt"
                                : (rawRemote.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? rawRemote : ("v" + rawRemote));
                            string _uRemClean = (remoteText ?? "").Trim();
                            if (_uRemClean.StartsWith("vdev-", StringComparison.OrdinalIgnoreCase)) _uRemClean = _uRemClean.Substring(1);
                            bool _uIsDev = (rbChanDev != null && rbChanDev.IsChecked == true) || _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase);
                            if (_uIsDev)
                            {
                                string _uRemSha = _uRemClean.StartsWith("dev-", StringComparison.OrdinalIgnoreCase) ? _uRemClean.Substring(4).Trim() : ((_uRemClean.LastIndexOf('(') >= 0 && _uRemClean.LastIndexOf(')') > _uRemClean.LastIndexOf('(') + 1) ? _uRemClean.Substring(_uRemClean.LastIndexOf('(') + 1, _uRemClean.LastIndexOf(')') - _uRemClean.LastIndexOf('(') - 1).Trim() : _uRemClean); if (_uRemSha.Length > 7) _uRemSha = _uRemSha.Substring(0, 7);
                                string _uLocSha = "";
                                try { _uLocSha = (CPH.GetGlobalVar<string>(GlobalPrefix + "installed_dev_sha", true) ?? "").Trim(); } catch { }
                                _uLocSha = ResolveInstalledDevShaWithFolderFallback(_uLocSha); string _uLocShort = _uLocSha.Length >= 7 ? _uLocSha.Substring(0, 7).ToLowerInvariant() : (_uLocSha.Length > 0 ? _uLocSha.ToLowerInvariant() : "unbekannt");
                                txtUpdBannerVer.Text = "v" + ScriptVersion + " • Commit " + _uLocShort + " (DEV)";
                                txtUpdBannerRemote.Text = "Remote-Version: v" + ScriptVersion + " • Commit " + _uRemSha + " (DEV)";
                            }
                            else
                            {
                                txtUpdBannerVer.Text = "v" + ScriptVersion + " (STABLE)";
                                txtUpdBannerRemote.Text = "Remote-Version: " + (_uRemClean == "unbekannt" || _uRemClean.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? _uRemClean : ("v" + _uRemClean));
                            }
                            if (avail)
                            {
                                styleUpdateBanner("outdated");
                                txtUpdResult.Text = "Update erforderlich! Neue Version auf GitHub verfügbar.";
                                if (showFooterStatus) setStatus("🔔 Update verfügbar: " + remoteText, brush(239, 68, 68));
                            }
                            else
                            {
                                styleUpdateBanner("ok");
                                txtUpdResult.Text = "Aktuell — du nutzt die neueste Version.";
                                if (showFooterStatus) setStatus("✅ Aktuell (" + remoteText + ")", brush(34, 197, 94));
                            }
                        }
                    }));
                }
                catch { }
            });
        };
        Action updateChanCards = delegate
        {
            bool dev = rbChanDev.IsChecked == true;
            bdChanDev.BorderBrush = dev ? brush(145, 70, 255) : brush(50, 50, 66);
            bdChanStable.BorderBrush = !dev ? brush(145, 70, 255) : brush(50, 50, 66);
        };
        rbChanStable.Checked += delegate
        {
            updateChanCards();
            if (!suppressChanCheck) runAsyncUpdateCheck("stable", false);
        };
        rbChanDev.Checked += delegate
        {
            updateChanCards();
            if (!suppressChanCheck) runAsyncUpdateCheck("dev", false);
        };

        btnCheckUpd.Click += delegate
        {
            runAsyncUpdateCheck(rbChanDev.IsChecked == true ? "dev" : "stable", true);
        };
        Action saveCurrentSettings = null;
        btnDlUpd.Click += delegate
        {
            string ch = rbChanDev.IsChecked == true ? "dev" : "stable";
            txtUpdResult.Text = "Lade update.sb herunter...";
            btnDlUpd.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string dlVer = ""; string sum = ""; bool ok = false;
                try
                {
                    ok = ch == "dev"
                        ? HandleGetUpdateDevChannel(working.Language, true, false, out dlVer, out sum, false)
                        : HandleGetUpdateStableChannel(working.Language, true, false, false, false, out dlVer, out sum);
                }
                catch (Exception ex) { sum = SanitizeLogText(ex.Message); }
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        if (isWindowClosed) return;
                        btnDlUpd.IsEnabled = true;
                        txtUpdResult.Text = sum;
                        setStatus(ok ? ("✅ Update geladen: " + dlVer) : "⚠️ Update-Download fehlgeschlagen.", ok ? brush(34, 197, 94) : brush(239, 68, 68));
                        if (ok)
                        {
                            if (saveCurrentSettings != null) saveCurrentSettings();
                            MessageBox.Show(
                                win,
                                "Update " + dlVer + " gespeichert (" + FormatChatSafePath(_lastDownloadedUpdatePath, false) + ") & in Zwischenablage kopiert!\n\nIn Streamer.bot: Import → Strg+V → Overwrite Existing → Import.\n\nAlle Einstellungen wurden gespeichert und dieses Fenster wird jetzt automatisch geschlossen, damit der Import in Streamer.bot nicht hängt.",
                                "Update heruntergeladen",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                            win.Close();
                        }
                    }));
                }
                catch { }
            });
        };
        btnRollback.Click += delegate
        {
            suppressChanCheck = true;
            rbChanStable.IsChecked = true;
            suppressChanCheck = false;
            txtUpdResult.Text = "Lade letztes Stable-Release für Rollback...";
            btnRollback.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string dlVer = ""; string sum = ""; bool ok = false;
                try { ok = HandleGetUpdateStableChannel(working.Language, true, false, true, false, out dlVer, out sum); }
                catch (Exception ex) { sum = SanitizeLogText(ex.Message); }
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        if (isWindowClosed) return;
                        btnRollback.IsEnabled = true;
                        txtUpdResult.Text = sum;
                        setStatus(ok ? ("⏪ Rollback geladen: " + dlVer) : "⚠️ Rollback fehlgeschlagen.", ok ? brush(245, 158, 11) : brush(239, 68, 68));
                        if (ok)
                        {
                            if (saveCurrentSettings != null) saveCurrentSettings();
                            MessageBox.Show(
                                win,
                                "Rollback auf " + dlVer + " gespeichert (" + FormatChatSafePath(_lastDownloadedUpdatePath, false) + ") & in Zwischenablage kopiert!\n\nIn Streamer.bot: Import → Strg+V → Overwrite Existing → Import.\n\nAlle Einstellungen wurden gespeichert und dieses Fenster wird jetzt automatisch geschlossen, damit der Import in Streamer.bot nicht hängt.",
                                "Rollback bereit",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                            win.Close();
                        }
                    }));
                }
                catch { }
            });
        };
        btnOpenUpdDir.Click += delegate
        {
            try { Directory.CreateDirectory(GetUpdateOutputDirectory()); Process.Start(new ProcessStartInfo(GetUpdateOutputDirectory()) { UseShellExecute = true }); } catch { }
        };

        // Tab 5 Live Status
        Action refreshLive = delegate
        {
            string dailyReq = GetGlobalStringRaw(VarDailyRequests);
            int tokSum = GetGlobalInt(VarDailyInputTokens, 0) + GetGlobalInt(VarDailyOutputTokens, 0); string dailyTok = tokSum.ToString(CultureInfo.InvariantCulture);
            string totReq = GetGlobalStringRaw(VarTotalRequests);
            bool keyOk = !string.IsNullOrEmpty(ReadSecretFile(ApiKeyFileName));
            txtLiveBadge.Text = keyOk ? "🟢 API-KEY BEREIT" : "🔴 API-KEY FEHLT";
            txtLiveBadge.Foreground = keyOk ? brush(74, 222, 128) : brush(248, 113, 113);
            txtLiveBox.Text = "Provider: " + working.Provider + " (" + (string.IsNullOrEmpty(working.Model) ? GetDefaultModelForProvider(working.Provider) : working.Model) + ")\n"
                + "Heute: " + (string.IsNullOrEmpty(dailyReq) ? "0" : dailyReq) + " / " + working.MaxDailyRequests + " Anfragen (" + (string.IsNullOrEmpty(dailyTok) ? "0" : dailyTok) + " Tokens)\n"
                + "Gesamt: " + (string.IsNullOrEmpty(totReq) ? "0" : totReq) + " Anfragen\n"
                + "API-Key Datei: " + (keyOk ? "Vorhanden" : "Fehlt (data\\api_key.txt)");
        };
        var liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        liveTimer.Tick += delegate { if (!isWindowClosed) refreshLive(); };
        liveTimer.Start();
        win.Closed += delegate { try { liveTimer.Stop(); } catch { } };

        btnClearMemory.Click += delegate { lock (StateLock) { ClearAllMemoryLocked(); } setStatus("🧹 AI-Gesprächsverlauf gelöscht.", brush(245, 158, 11)); refreshLive(); };
        btnResetDaily.Click += delegate { SetVar(VarDailyRequests, "0"); SetVar(VarDailyInputTokens, "0"); SetVar(VarDailyOutputTokens, "0"); setStatus("🔄 Tageslimit-Zähler zurückgesetzt.", brush(34, 197, 94)); refreshLive(); };
        btnOpenPluginDir.Click += delegate { try { Directory.CreateDirectory(GetPluginRootDirectory()); Process.Start(new ProcessStartInfo(GetPluginRootDirectory()) { UseShellExecute = true }); } catch { } };
        btnOpenDataDir.Click += delegate { try { Directory.CreateDirectory(GetDataDirectory()); Process.Start(new ProcessStartInfo(GetDataDirectory()) { UseShellExecute = true }); } catch { } };
        btnOpenBackupsDir.Click += delegate { try { Directory.CreateDirectory(GetSettingsBackupsDirectory()); Process.Start(new ProcessStartInfo(GetSettingsBackupsDirectory()) { UseShellExecute = true }); } catch { } };
        btnOpenGitHub.Click += delegate { try { Process.Start(new ProcessStartInfo(GitHubRepoUrl) { UseShellExecute = true }); } catch { } };

        // Tab 6 Changelog
        string curLogMode = string.Equals(working.UpdateChannel, "stable", StringComparison.OrdinalIgnoreCase) ? "stable" : "dev";
        bool changelogLoaded = false;
        Action<string> loadChangelog = delegate (string mode)
        {
            curLogMode = mode;
            changelogLoaded = true;
            txtChangelogMeta.Text = "Lade GitHub-Verlauf (" + mode + ")...";
            pnlChangelogList.Children.Clear();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string url = mode == "dev"
                    ? GitHubDevCommitsListUrl
                    : GitHubReleasesListUrl;
                string json = null;
                try { json = HttpGetBounded(url, "api.github.com", "application/vnd.github+json", 8000, MaxChangelogJsonBytes); } catch { }
                if (isWindowClosed) return;
                try
                {
                    win.Dispatcher.Invoke(new Action(delegate
                    {
                        if (isWindowClosed) return;
                        pnlChangelogList.Children.Clear();
                        if (string.IsNullOrWhiteSpace(json)) { txtChangelogMeta.Text = "⚠️ Konnte GitHub-Changelog nicht laden."; return; }
                        try
                        {
                            JArray arr = JArray.Parse(json);
                            txtChangelogMeta.Text = "Quelle: " + GitHubRepoOwner + "/" + GitHubRepoName + " (Branch: " + (mode == "dev" ? "dev" : "main") + ")  •  " + arr.Count + " Einträge  •  Stand: " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                            for (int i = 0; i < arr.Count; i++)
                            {
                                JObject item = arr[i] as JObject;
                                if (item == null) continue;
                                string title = mode == "dev"
                                    ? (item.SelectToken("commit.message")?.ToString() ?? "").Split('\n')[0].Trim()
                                    : (item["name"]?.ToString() ?? item["tag_name"]?.ToString() ?? "").Trim();
                                string shaOrTag = mode == "dev"
                                    ? ((item["sha"]?.ToString() ?? "").Length >= 7 ? item["sha"].ToString().Substring(0, 7) : "")
                                    : (item["tag_name"]?.ToString() ?? "");
                                string rawDate = mode == "dev"
                                    ? (item.SelectToken("commit.author.date")?.ToString() ?? item.SelectToken("commit.committer.date")?.ToString() ?? "")
                                    : (item["published_at"]?.ToString() ?? item["created_at"]?.ToString() ?? "");
                                string dateStr = "";
                                DateTime dtParsed;
                                if (!string.IsNullOrEmpty(rawDate) && DateTime.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out dtParsed))
                                    dateStr = dtParsed.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
                                string htmlUrl = item["html_url"]?.ToString() ?? GitHubRepoUrl;

                                string badgeText = mode == "dev" ? "COMMIT" : "RELEASE";
                                string lowerT = title.ToLowerInvariant();
                                if (mode == "dev")
                                {
                                    if (lowerT.StartsWith("fix") || lowerT.Contains("bugfix") || lowerT.Contains("hotfix")) badgeText = "FIX";
                                    else if (lowerT.StartsWith("feat") || lowerT.StartsWith("add ")) badgeText = "FEAT";
                                    else if (lowerT.StartsWith("chore") || lowerT.StartsWith("refactor") || lowerT.StartsWith("docs")) badgeText = "CHORE";
                                }

                                SolidColorBrush bBg = brush(34, 34, 46);
                                SolidColorBrush bBd = brush(78, 78, 102);
                                SolidColorBrush bFg = brush(210, 210, 228);
                                if (badgeText == "FIX") { bBg = brush(20, 50, 34); bBd = brush(34, 197, 94); bFg = brush(74, 222, 128); }
                                else if (badgeText == "FEAT" || badgeText == "RELEASE") { bBg = brush(46, 34, 72); bBd = brush(145, 70, 255); bFg = brush(196, 155, 255); }

                                var card = new Border { Background = brush(23, 23, 30), BorderBrush = brush(50, 50, 66), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 8) };
                                var stack = new StackPanel();
                                var topDock = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 6) };

                                string openUrl = htmlUrl;
                                var btnOpen = new Button { Content = "↗ GitHub", Style = (Style)win.FindResource("DarkButton"), Padding = new Thickness(10, 3, 10, 3), FontSize = 11.5 };
                                btnOpen.Click += delegate { try { Process.Start(new ProcessStartInfo(openUrl) { UseShellExecute = true }); } catch { } };
                                DockPanel.SetDock(btnOpen, Dock.Right);
                                topDock.Children.Add(btnOpen);

                                var leftMeta = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                                var badge = new Border { Background = bBg, BorderBrush = bBd, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 8, 0) };
                                badge.Child = new TextBlock { Text = badgeText, Foreground = bFg, FontSize = 10.5, FontWeight = FontWeights.Bold };
                                leftMeta.Children.Add(badge);
                                if (!string.IsNullOrEmpty(shaOrTag))
                                    leftMeta.Children.Add(new TextBlock { Text = shaOrTag, Foreground = brush(167, 139, 250), FontFamily = new FontFamily("Consolas"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                                if (!string.IsNullOrEmpty(dateStr))
                                    leftMeta.Children.Add(new TextBlock { Text = dateStr, Foreground = brush(140, 140, 165), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
                                DockPanel.SetDock(leftMeta, Dock.Left);
                                topDock.Children.Add(leftMeta);

                                stack.Children.Add(topDock);
                                stack.Children.Add(new TextBlock { Text = title, Foreground = brush(240, 240, 248), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                                card.Child = stack;
                                pnlChangelogList.Children.Add(card);
                            }
                        }
                        catch { txtChangelogMeta.Text = "⚠️ Ungültige GitHub-Antwort."; }
                    }));
                }
                catch { }
            });
        };
        btnLogDev.Click += delegate { loadChangelog("dev"); };
        btnLogStable.Click += delegate { loadChangelog("stable"); };
        btnLogRefresh.Click += delegate { loadChangelog(curLogMode); };
        btnLogOpenGitHub.Click += delegate { try { Process.Start(new ProcessStartInfo(GitHubRepoUrl) { UseShellExecute = true }); } catch { } };

        // Tab Navigation
        Action<int> selectTab = delegate (int idx)
        {
            for (int i = 0; i < tabPanels.Length; i++)
            {
                bool active = (i == idx);
                tabPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                navBtns[i].Foreground = active ? brush(240, 240, 248) : brush(154, 154, 176);
                navBtns[i].BorderBrush = active ? brush(145, 70, 255) : Brushes.Transparent;
            }
            if (idx == 5 && !changelogLoaded) loadChangelog(curLogMode);
        };
        for (int i = 0; i < navBtns.Length; i++) { int t = i; navBtns[i].Click += delegate { selectTab(t); }; }
        selectTab(0);

        // Tab 1 Sub-Navigation (Allgemein / Erweitert - Live-Variablen-Editor)
        var tab1SubBtns = new Button[]
        {
            (Button)win.FindName("Tab1SubBtn0"),
            (Button)win.FindName("Tab1SubBtn1")
        };
        var tab1SubPanels = new UIElement[]
        {
            (UIElement)win.FindName("Tab1SubPanel0"),
            (UIElement)win.FindName("Tab1SubPanel1")
        };
        ConvertContainerToMasonry(tab1SubPanels[0] as FrameworkElement, 340.0, 3, 14.0);

        var cmbVarCat = (ComboBox)win.FindName("CmbVarCat");
        var txtVarSearch = (TextBox)win.FindName("TxtVarSearch");
        var btnVarReload = (Button)win.FindName("BtnVarReload");
        var listPluginVars = (ListBox)win.FindName("ListPluginVars");
        var txtVarSelKey = (TextBlock)win.FindName("TxtVarSelKey");
        var txtVarSelDesc = (TextBlock)win.FindName("TxtVarSelDesc");
        var pnlVarEditInt = (StackPanel)win.FindName("PnlVarEditInt");
        var txtVarIntVal = (TextBox)win.FindName("TxtVarIntVal");
        var btnVarMinus10 = (Button)win.FindName("BtnVarMinus10");
        var btnVarMinus1 = (Button)win.FindName("BtnVarMinus1");
        var btnVarPlus1 = (Button)win.FindName("BtnVarPlus1");
        var btnVarPlus10 = (Button)win.FindName("BtnVarPlus10");
        var btnVarZero = (Button)win.FindName("BtnVarZero");
        var pnlVarEditBool = (StackPanel)win.FindName("PnlVarEditBool");
        var btnVarBoolTrue = (Button)win.FindName("BtnVarBoolTrue");
        var btnVarBoolFalse = (Button)win.FindName("BtnVarBoolFalse");
        var pnlVarEditStr = (StackPanel)win.FindName("PnlVarEditStr");
        var txtVarStrVal = (TextBox)win.FindName("TxtVarStrVal");
        var btnVarApply = (Button)win.FindName("BtnVarApply");
        var btnVarReset = (Button)win.FindName("BtnVarReset");
        var btnVarUnset = (Button)win.FindName("BtnVarUnset");
        var txtCustomVarKey = (TextBox)win.FindName("TxtCustomVarKey");
        var cmbCustomVarType = (ComboBox)win.FindName("CmbCustomVarType");
        var txtCustomVarVal = (TextBox)win.FindName("TxtCustomVarVal");
        var btnCustomVarApply = (Button)win.FindName("BtnCustomVarApply");

        cmbCustomVarType.Items.Add("string");
        cmbCustomVarType.Items.Add("int");
        cmbCustomVarType.Items.Add("long");
        cmbCustomVarType.Items.Add("bool");
        cmbCustomVarType.SelectedIndex = 0;

        PluginVarDescriptor[] allPluginVars = GetKnownPluginVariables();
        List<PluginVarDescriptor> filteredPluginVars = new List<PluginVarDescriptor>();
        bool pluginVarBoolDraft = false;
        bool suppressPluginVarCatChange = false;

        Func<byte, byte, byte, SolidColorBrush> tab1Brush = delegate (byte r, byte g, byte b)
        {
            return new SolidColorBrush(Color.FromRgb(r, g, b));
        };

        Action rebuildPluginVarCategories = delegate
        {
            suppressPluginVarCatChange = true;
            string prevCat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : "Alle Kategorien";
            cmbVarCat.Items.Clear();
            cmbVarCat.Items.Add("Alle Kategorien");
            var seenCats = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                string c = allPluginVars[i].Category;
                if (!string.IsNullOrEmpty(c) && !seenCats.ContainsKey(c)) { seenCats[c] = true; cmbVarCat.Items.Add(c); }
            }
            int catIdx = 0;
            for (int i = 0; i < cmbVarCat.Items.Count; i++)
            {
                if (string.Equals(cmbVarCat.Items[i].ToString(), prevCat, StringComparison.OrdinalIgnoreCase))
                {
                    catIdx = i;
                    break;
                }
            }
            cmbVarCat.SelectedIndex = catIdx;
            suppressPluginVarCatChange = false;
        };
        rebuildPluginVarCategories();

        Action<bool> updatePluginVarBoolDraftUi = delegate (bool val)
        {
            pluginVarBoolDraft = val;
            btnVarBoolTrue.Opacity = val ? 1.0 : 0.45;
            btnVarBoolFalse.Opacity = val ? 0.45 : 1.0;
        };

        Action loadSelectedPluginVarIntoEditor = delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string curVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
            string persistTag = d.Persisted ? "" : "  [TEMP]";
            txtVarSelKey.Text = d.Key + "  [" + d.Type.ToUpperInvariant() + "]" + persistTag;
            txtVarSelDesc.Text = d.Description;
            bool isNum = d.Type == "int" || d.Type == "long";
            pnlVarEditInt.Visibility = isNum ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditBool.Visibility = d.Type == "bool" ? Visibility.Visible : Visibility.Collapsed;
            pnlVarEditStr.Visibility = (!isNum && d.Type != "bool") ? Visibility.Visible : Visibility.Collapsed;
            if (isNum) txtVarIntVal.Text = string.IsNullOrEmpty(curVal) ? "0" : curVal;
            else if (d.Type == "bool") updatePluginVarBoolDraftUi(string.Equals(curVal, "true", StringComparison.OrdinalIgnoreCase));
            else txtVarStrVal.Text = curVal;
        };

        Action<bool> refreshPluginVarsList = delegate (bool reloadDescriptors)
        {
            if (reloadDescriptors)
            {
                allPluginVars = GetKnownPluginVariables();
                rebuildPluginVarCategories();
            }
            string prevKey = (listPluginVars.SelectedIndex >= 0 && listPluginVars.SelectedIndex < filteredPluginVars.Count)
                ? filteredPluginVars[listPluginVars.SelectedIndex].Key : null;
            string cat = cmbVarCat.SelectedItem != null ? cmbVarCat.SelectedItem.ToString() : "Alle Kategorien";
            string q = (txtVarSearch.Text ?? "").Trim().ToLowerInvariant();
            filteredPluginVars.Clear();
            listPluginVars.Items.Clear();
            int selIdx = -1;
            for (int i = 0; i < allPluginVars.Length; i++)
            {
                PluginVarDescriptor d = allPluginVars[i];
                if (cat != "Alle Kategorien" && !string.Equals(d.Category, cat, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(q) &&
                    d.Key.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 &&
                    d.Description.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
                filteredPluginVars.Add(d);
                string liveVal = ReadLivePluginVariable(d.Key, d.Type, d.Persisted);
                string shortVal = liveVal.Length > 28 ? (liveVal.Substring(0, 25) + "...") : liveVal;
                string tag = d.Type == "int" ? "[INT] " : (d.Type == "long" ? "[LONG]" : (d.Type == "bool" ? "[BOOL]" : "[STR] "));
                string tempTag = d.Persisted ? "" : "[TEMP] ";
                listPluginVars.Items.Add(tag + " " + tempTag + d.Key + "  =  " + (string.IsNullOrEmpty(shortVal) ? "\"\"" : shortVal));
                if (prevKey != null && string.Equals(prevKey, d.Key, StringComparison.OrdinalIgnoreCase))
                    selIdx = filteredPluginVars.Count - 1;
            }
            if (selIdx >= 0) listPluginVars.SelectedIndex = selIdx;
            else if (listPluginVars.Items.Count > 0) listPluginVars.SelectedIndex = 0;
            loadSelectedPluginVarIntoEditor();
        };

        Action<int> selectTab1Sub = delegate (int idx)
        {
            for (int i = 0; i < tab1SubPanels.Length; i++)
            {
                bool active = (i == idx);
                tab1SubPanels[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                tab1SubBtns[i].Background = active ? tab1Brush(46, 34, 72) : tab1Brush(42, 42, 56);
                tab1SubBtns[i].BorderBrush = active ? tab1Brush(145, 70, 255) : tab1Brush(66, 66, 86);
                tab1SubBtns[i].Foreground = active ? tab1Brush(215, 194, 255) : tab1Brush(220, 220, 235);
            }
            if (idx == 1) refreshPluginVarsList(true);
        };
        tab1SubBtns[0].Click += delegate { selectTab1Sub(0); };
        tab1SubBtns[1].Click += delegate { selectTab1Sub(1); };
        selectTab1Sub(0);

        cmbVarCat.SelectionChanged += delegate { if (!suppressPluginVarCatChange) refreshPluginVarsList(false); };
        txtVarSearch.TextChanged += delegate { refreshPluginVarsList(false); };
        btnVarReload.Click += delegate { refreshPluginVarsList(true); setStatus("🔄 Alle Live-Variablen frisch aus Streamer.bot geladen.", brush(34, 197, 94)); };
        listPluginVars.SelectionChanged += delegate { loadSelectedPluginVarIntoEditor(); };

        Action<long> stepPluginVarNum = delegate (long delta)
        {
            long cur;
            long.TryParse((txtVarIntVal.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out cur);
            txtVarIntVal.Text = (cur + delta).ToString(CultureInfo.InvariantCulture);
        };
        btnVarMinus10.Click += delegate { stepPluginVarNum(-10); };
        btnVarMinus1.Click += delegate { stepPluginVarNum(-1); };
        btnVarPlus1.Click += delegate { stepPluginVarNum(1); };
        btnVarPlus10.Click += delegate { stepPluginVarNum(10); };
        btnVarZero.Click += delegate { txtVarIntVal.Text = "0"; };
        btnVarBoolTrue.Click += delegate { updatePluginVarBoolDraftUi(true); };
        btnVarBoolFalse.Click += delegate { updatePluginVarBoolDraftUi(false); };

        btnVarApply.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            bool isNum = d.Type == "int" || d.Type == "long";
            string raw = isNum ? txtVarIntVal.Text : (d.Type == "bool" ? (pluginVarBoolDraft ? "true" : "false") : txtVarStrVal.Text);
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, raw, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                setStatus("✅ Live gesetzt: " + d.Key + " = " + raw, brush(34, 197, 94));
            }
            else
            {
                setStatus("⚠️ Fehler: " + err, brush(245, 158, 11));
            }
        };
        btnVarReset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            string err;
            if (WriteLivePluginVariable(d.Key, d.Type, d.DefaultValue, d.Persisted, out err))
            {
                refreshPluginVarsList(false);
                setStatus("↺ Auf Standard zurückgesetzt: " + d.Key + " = " + d.DefaultValue, brush(34, 197, 94));
            }
        };
        btnVarUnset.Click += delegate
        {
            int idx = listPluginVars.SelectedIndex;
            if (idx < 0 || idx >= filteredPluginVars.Count) return;
            PluginVarDescriptor d = filteredPluginVars[idx];
            try
            {
                CPH.UnsetGlobalVar(d.Key, d.Persisted);
                refreshPluginVarsList(false);
                setStatus("🗑️ Variable gelöscht (Unset): " + d.Key, brush(245, 158, 11));
            }
            catch (Exception ex) { setStatus("⚠️ Unset fehlgeschlagen: " + SanitizeLogText(ex.Message), brush(239, 68, 68)); }
        };
        btnCustomVarApply.Click += delegate
        {
            string k = (txtCustomVarKey.Text ?? "").Trim();
            string t = cmbCustomVarType.SelectedItem != null ? cmbCustomVarType.SelectedItem.ToString() : "string";
            string v = txtCustomVarVal.Text ?? "";
            string err;
            if (WriteLivePluginVariable(k, t, v, true, out err))
            {
                refreshPluginVarsList(true);
                setStatus("✅ Freie Variable live gesetzt: " + k + " (" + t + ") = " + v, brush(34, 197, 94));
            }
            else
            {
                setStatus("⚠️ " + err, brush(245, 158, 11));
            }
        };

        Action<AiPluginSettings> bindToUi = delegate (AiPluginSettings s)
        {
            txtVerBadge.Text = "v" + ScriptVersion;
            bool isDev = string.Equals(s.UpdateChannel, "dev", StringComparison.OrdinalIgnoreCase);
            txtChanBadge.Text = "CHANNEL: " + (isDev ? "DEV" : "STABLE");
            bdChanBadge.Background = isDev ? brush(58, 43, 18) : brush(20, 50, 34);
            bdChanBadge.BorderBrush = isDev ? brush(180, 116, 9) : brush(34, 197, 94);
            txtChanBadge.Foreground = isDev ? brush(251, 191, 36) : brush(74, 222, 128);

            chkEnabled.IsChecked = s.Enabled;
            cmbProvider.SelectedItem = s.Provider; if (cmbProvider.SelectedIndex < 0) cmbProvider.SelectedIndex = 0;
            txtModel.Text = s.Model ?? "";
            txtFallbackModel.Text = s.FallbackModel ?? "";
            txtApiUrl.Text = s.ApiUrl ?? "";
            chkLocalHttp.IsChecked = s.AllowInsecureLocalHttp;
            txtSystemPrompt.Text = s.SystemPrompt ?? DefaultSystemPrompt;
            txtTemp.Text = s.Temperature.ToString("0.##", CultureInfo.InvariantCulture);
            txtMaxTokens.Text = s.MaxOutputTokens.ToString(CultureInfo.InvariantCulture);
            txtThinking.Text = s.GeminiThinkingBudget.ToString(CultureInfo.InvariantCulture);
            txtTimeout.Text = s.TimeoutSeconds.ToString(CultureInfo.InvariantCulture);

            cmbAllowedRoles.SelectedItem = s.AllowedRoles; if (cmbAllowedRoles.SelectedIndex < 0) cmbAllowedRoles.SelectedIndex = 0;
            txtMaxDaily.Text = s.MaxDailyRequests.ToString(CultureInfo.InvariantCulture);
            txtGlobalCd.Text = s.GlobalCooldownSeconds.ToString(CultureInfo.InvariantCulture);
            txtUserCd.Text = s.UserCooldownSeconds.ToString(CultureInfo.InvariantCulture);
            txtMaxPrompt.Text = s.MaxPromptLength.ToString(CultureInfo.InvariantCulture);
            chkModBypass.IsChecked = s.ModBypassCooldown;
            cmbMemoryMode.SelectedItem = s.MemoryMode; if (cmbMemoryMode.SelectedIndex < 0) cmbMemoryMode.SelectedIndex = 0;
            txtMemoryTurns.Text = s.MemoryTurns.ToString(CultureInfo.InvariantCulture);
            txtMaxChatMsgs.Text = s.MaxChatMessages.ToString(CultureInfo.InvariantCulture);
            chkMentionUser.IsChecked = s.MentionUser;
            chkStripMd.IsChecked = s.StripMarkdown;

            string effectiveLang = string.IsNullOrWhiteSpace(s.Language) ? GetStoredLanguageFast() : NormalizeLanguage(s.Language);
            cmbLang.SelectedItem = effectiveLang; if (cmbLang.SelectedIndex < 0) cmbLang.SelectedIndex = 0;
            applyGuiLanguage(effectiveLang);
            if (listMsgs.Items.Count > 0 && listMsgs.SelectedIndex < 0) listMsgs.SelectedIndex = 0;
            loadSelectedMsg();

            suppressChanCheck = true;
            rbChanDev.IsChecked = isDev; rbChanStable.IsChecked = !isDev; updateChanCards();
            suppressChanCheck = false;
            chkAutoUpd.IsChecked = s.CheckForUpdates;
            chkNotifyChat.IsChecked = s.UpdateNotifyChat;
            chkDebug.IsChecked = s.DebugMode;
            txtUpdBannerVer.Text = $"v{ScriptVersion} ({s.UpdateChannel.ToUpperInvariant()})";
            refreshLive();
        };
        bindToUi(working);
        runAsyncUpdateCheck(working.UpdateChannel, false);
        setStatus(UiText("footer.ready", currentGuiLang) + "  •  " + FormatChatSafePath(GetSettingsFilePath(), false), brush(34, 197, 94));

        btnMigrateLegacy.Click += delegate
        {
            if (!HasLegacySettings()) { MessageBox.Show(win, "Keine alten Legacy-Einstellungen gefunden.", "Migration", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            ApplyLegacySettingsTo(working);
            working.Normalize();
            bindToUi(working);
            setStatus("✅ Legacy-Werte übernommen (Speichern nicht vergessen).", brush(169, 112, 255));
        };

        btnCancel.Click += delegate { win.Close(); };
        btnDefaults.Click += delegate
        {
            if (MessageBox.Show(win, UiText("dialog.defaultsPrompt", currentGuiLang), UiText("dialog.defaultsTitle", currentGuiLang), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            working = AiPluginSettings.CreateDefaults();
            bindToUi(working);
            setStatus(UiText("status.defaultsLoaded", currentGuiLang), brush(245, 158, 11));
        };
        saveCurrentSettings = delegate
        {
            working.Enabled = chkEnabled.IsChecked == true;
            working.Provider = cmbProvider.SelectedItem != null ? cmbProvider.SelectedItem.ToString() : DefaultProvider;
            working.Model = (txtModel.Text ?? "").Trim();
            working.FallbackModel = (txtFallbackModel.Text ?? "").Trim();
            working.ApiUrl = (txtApiUrl.Text ?? "").Trim();
            working.AllowInsecureLocalHttp = chkLocalHttp.IsChecked == true;
            working.SystemPrompt = (txtSystemPrompt.Text ?? "").Trim();
            double dVal; int iVal;
            if (double.TryParse((txtTemp.Text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out dVal)) working.Temperature = dVal;
            if (int.TryParse(txtMaxTokens.Text, out iVal)) working.MaxOutputTokens = iVal;
            if (int.TryParse(txtThinking.Text, out iVal)) working.GeminiThinkingBudget = iVal;
            if (int.TryParse(txtTimeout.Text, out iVal)) working.TimeoutSeconds = iVal;
            working.AllowedRoles = cmbAllowedRoles.SelectedItem != null ? cmbAllowedRoles.SelectedItem.ToString() : "everyone";
            if (int.TryParse(txtMaxDaily.Text, out iVal)) working.MaxDailyRequests = iVal;
            if (int.TryParse(txtGlobalCd.Text, out iVal)) working.GlobalCooldownSeconds = iVal;
            if (int.TryParse(txtUserCd.Text, out iVal)) working.UserCooldownSeconds = iVal;
            if (int.TryParse(txtMaxPrompt.Text, out iVal)) working.MaxPromptLength = iVal;
            working.ModBypassCooldown = chkModBypass.IsChecked == true;
            working.MemoryMode = cmbMemoryMode.SelectedItem != null ? cmbMemoryMode.SelectedItem.ToString() : "channel";
            if (int.TryParse(txtMemoryTurns.Text, out iVal)) working.MemoryTurns = iVal;
            if (int.TryParse(txtMaxChatMsgs.Text, out iVal)) working.MaxChatMessages = iVal;
            working.MentionUser = chkMentionUser.IsChecked == true;
            working.StripMarkdown = chkStripMd.IsChecked == true;
            working.Language = cmbLang.SelectedItem != null ? cmbLang.SelectedItem.ToString() : DetectSystemLanguage();
            working.UpdateChannel = rbChanDev.IsChecked == true ? "dev" : "stable";
            working.CheckForUpdates = chkAutoUpd.IsChecked == true;
            working.UpdateNotifyChat = chkNotifyChat.IsChecked == true;
            working.DebugMode = chkDebug.IsChecked == true;
            working.Normalize();

            if (SaveSettingsWithBackup(working, true))
            {
                bindToUi(working);
                setStatus(UiTextFmt("status.saved", currentGuiLang, DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)), brush(34, 197, 94));
            }
            else
            {
                setStatus(UiText("status.saveError", currentGuiLang), brush(239, 68, 68));
                MessageBox.Show(win, UiText("status.saveError", currentGuiLang), UiText("dialog.saveErrorTitle", currentGuiLang), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        btnSave.Click += delegate { saveCurrentSettings(); };

        return win;
    }


    private string ResolveInstalledDevShaWithFolderFallback(string rawSha)
    {
        string s = (rawSha ?? "").Trim().ToLowerInvariant();
        if (s.StartsWith("dev-", StringComparison.Ordinal)) s = s.Substring(4).Trim();
        if (string.IsNullOrEmpty(s))
        {
            try
            {
                string updDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "plugins", GitHubRepoName, "updates");
                if (Directory.Exists(updDir))
                {
                    string latestDir = null;
                    DateTime latestWt = DateTime.MinValue;
                    string[] dirs = Directory.GetDirectories(updDir, "dev-*");
                    for (int di = 0; di < dirs.Length; di++)
                    {
                        DateTime wt = Directory.GetLastWriteTimeUtc(dirs[di]);
                        if (wt > latestWt) { latestWt = wt; latestDir = Path.GetFileName(dirs[di]); }
                    }
                    if (!string.IsNullOrEmpty(latestDir) && latestDir.Length > 4)
                        s = latestDir.Substring(4).Trim().ToLowerInvariant();
                }
            }
            catch { }
        }
        return s.Length > 7 ? s.Substring(0, 7) : s;
    }

    // -------------------------------------------------------------------------
    // Responsives Masonry-Kachel-Panel (3 -> 2 -> 1 Spalte, 100% Height)
    // -------------------------------------------------------------------------
    private sealed class MasonryPanel : Panel
    {
        public double MinColumnWidth { get; set; }
        public int MaxColumns { get; set; }
        public double Spacing { get; set; }

        public MasonryPanel()
        {
            MinColumnWidth = 340.0;
            MaxColumns = 3;
            Spacing = 14.0;
        }

        private int GetColumnCount(double availableWidth, int visibleCount)
        {
            int maxAllowed = MaxColumns < 1 ? 1 : MaxColumns;
            if (visibleCount > 0 && visibleCount < maxAllowed)
                maxAllowed = visibleCount;
            if (double.IsInfinity(availableWidth) || double.IsNaN(availableWidth) || availableWidth <= 0)
                return maxAllowed;
            double step = (MinColumnWidth > 1.0 ? MinColumnWidth : 340.0) + Spacing;
            int cols = (int)Math.Floor((availableWidth + Spacing) / step);
            if (cols < 1) cols = 1;
            if (cols > maxAllowed) cols = maxAllowed;
            return cols;
        }

        private static int FindShortestColumn(double[] heights)
        {
            int best = 0;
            double bestVal = heights[0];
            for (int i = 1; i < heights.Length; i++)
            {
                if (heights[i] < bestVal) { bestVal = heights[i]; best = i; }
            }
            return best;
        }

        private static double FindMaxHeight(double[] heights)
        {
            double maxVal = 0.0;
            for (int i = 0; i < heights.Length; i++)
                if (heights[i] > maxVal) maxVal = heights[i];
            return maxVal;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(availableSize.Width, visibleCount);
            bool infW = double.IsInfinity(availableSize.Width) || double.IsNaN(availableSize.Width);
            double colWidth = infW ? MinColumnWidth : Math.Floor((availableSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                child.Measure(new Size(colWidth, double.PositiveInfinity));
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
            }

            double totalW = infW ? cols * colWidth + Spacing * (cols - 1) : availableSize.Width;
            return new Size(totalW, FindMaxHeight(colHeights));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int visibleCount = 0;
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i].Visibility != Visibility.Collapsed) visibleCount++;

            int cols = GetColumnCount(finalSize.Width, visibleCount);
            double colWidth = Math.Floor((finalSize.Width - Spacing * (cols - 1)) / cols);
            if (colWidth < 120.0) colWidth = 120.0;

            var colItems = new List<UIElement>[cols];
            for (int c = 0; c < cols; c++) colItems[c] = new List<UIElement>();

            double[] colHeights = new double[cols];
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                UIElement child = InternalChildren[i];
                if (child.Visibility == Visibility.Collapsed) continue;
                int shortest = FindShortestColumn(colHeights);
                if (colHeights[shortest] > 0.0) colHeights[shortest] += Spacing;
                colHeights[shortest] += child.DesiredSize.Height;
                colItems[shortest].Add(child);
            }

            double maxColHeight = FindMaxHeight(colHeights);
            double targetHeight = maxColHeight;
            if (!double.IsInfinity(finalSize.Height) && !double.IsNaN(finalSize.Height) && finalSize.Height > targetHeight)
                targetHeight = finalSize.Height;

            for (int c = 0; c < cols; c++)
            {
                List<UIElement> list = colItems[c];
                if (list.Count == 0) continue;
                double x = c * (colWidth + Spacing);
                double y = 0.0;
                double extra = targetHeight - colHeights[c];
                if (extra < 0.0) extra = 0.0;

                for (int k = 0; k < list.Count; k++)
                {
                    UIElement child = list[k];
                    double h = child.DesiredSize.Height;
                    if (k == list.Count - 1) h += extra;
                    child.Arrange(new Rect(x, y, colWidth, h));
                    y += h + Spacing;
                }
            }

            return new Size(finalSize.Width, targetHeight);
        }
    }

    private static MasonryPanel ConvertContainerToMasonry(FrameworkElement container, double minColumnWidth = 340.0, int maxColumns = 3, double spacing = 14.0)
    {
        if (container == null) return null;
        Panel sourcePanel = container as Panel;
        ScrollViewer targetSv = container as ScrollViewer;
        if (targetSv != null)
            sourcePanel = targetSv.Content as Panel;
        if (sourcePanel == null) return null;

        var rawItems = new List<UIElement>();
        for (int i = 0; i < sourcePanel.Children.Count; i++)
            rawItems.Add(sourcePanel.Children[i]);
        sourcePanel.Children.Clear();

        var cards = new List<UIElement>();
        for (int i = 0; i < rawItems.Count; i++)
        {
            StackPanel sp = rawItems[i] as StackPanel;
            if (sp != null && sp.Children.Count > 0)
            {
                bool allBorders = true;
                for (int j = 0; j < sp.Children.Count; j++)
                    if (!(sp.Children[j] is Border)) { allBorders = false; break; }
                if (allBorders)
                {
                    var sub = new List<UIElement>();
                    for (int j = 0; j < sp.Children.Count; j++) sub.Add(sp.Children[j]);
                    sp.Children.Clear();
                    cards.AddRange(sub);
                    continue;
                }
            }
            cards.Add(rawItems[i]);
        }

        var masonry = new MasonryPanel
        {
            MinColumnWidth = minColumnWidth,
            MaxColumns = maxColumns,
            Spacing = spacing,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 0, 4, 8)
        };

        for (int i = 0; i < cards.Count; i++)
        {
            FrameworkElement fe = cards[i] as FrameworkElement;
            if (fe != null)
            {
                fe.Width = double.NaN;
                fe.VerticalAlignment = VerticalAlignment.Stretch;
                fe.Margin = new Thickness(0);
            }
            masonry.Children.Add(cards[i]);
        }

        if (targetSv != null)
        {
            targetSv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            targetSv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            targetSv.Content = masonry;
            return masonry;
        }

        Grid hostGrid = container as Grid;
        if (hostGrid != null)
        {
            hostGrid.ColumnDefinitions.Clear();
            hostGrid.RowDefinitions.Clear();
            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = masonry
            };
            hostGrid.Children.Add(sv);
        }
        return masonry;
    }
}
