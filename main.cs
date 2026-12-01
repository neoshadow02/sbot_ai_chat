// =============================================================================
// Streamer.bot Extension: AI Chat (!ai)
// Repository: https://github.com/neoshadow02/sbot_ai_chat
// Author: NEoShadow02
// Compatible with: C# 7.3 / .NET Framework 4.8 (Streamer.bot v0.2.4+ / v1.0+)
// Required References: mscorlib.dll, System.dll, System.Core.dll, .\Newtonsoft.Json.dll
//
// Features:
// - Multi-Provider AI Support: Google Gemini (native), OpenAI, Anthropic Claude,
//   OpenRouter, Groq, Local Ollama, and any Custom OpenAI-compatible API
// - Built-in Cost-Protection Guardrails: Daily Request Cap, Global & User
//   Cooldowns, Max Prompt Length, Max Output Tokens, Gemini Thinking-Budget
//   Control, Token Usage Stats, Kill-Switch (!ai on/off), Role Permissions
// - Secure API Key Loading: Local file (plugins\sbot_ai_chat\data\api_key.txt) or Env Var
//   (SBOT_AI_CHAT_API_KEY) recommended; never exported in import.sb/update.sb
// - 8 Built-in Languages (de, en, es, fr, pt-br, tr, nl, pl) + custom mode
// - Hardened GitHub Releases Update Checker & 1-Click Safe Core Downloader
// =============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public class CPHInline
{
    // -------------------------------------------------------------------------
    // PROJECT & UPDATE CONSTANTS
    // -------------------------------------------------------------------------
    private const string ScriptVersion = "1.0.2";
    private const string GitHubRepoOwner = "neoshadow02";
    private const string GitHubRepoName = "sbot_ai_chat";
    private const string GitHubRepoUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName;
    private const string GitHubLatestReleaseUrl = "https://api.github.com/repos/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleasesFallbackUrl = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/releases/latest";
    private const string GitHubReleaseUrlPrefix = "https://github.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/";
    private const string GitHubRawFileUrlTemplate = "https://raw.githubusercontent.com/" + GitHubRepoOwner + "/" + GitHubRepoName + "/{0}/{1}";

    private const string LogTag = "[AIChat]";
    private const string GlobalPrefix = "AICHAT_";
    private const string PluginsRootFolderName = "plugins";
    private const string PluginUpdatesFolderName = "updates";
    private const string PluginUpdatesVersionFolderName = "version";
    private const string PluginDataFolderName = "data";
    private const string PluginReadmeLinkFileName = "readme.lnk";
    private const string PluginReadmeUrlFallbackFileName = "readme.url";
    private const string ApiKeyFileName = "api_key.txt";
    private const string ApiKeyEnvVar = "SBOT_AI_CHAT_API_KEY";
    private const string GitHubTokenFileName = "github_token.txt";
    private const string GitHubTokenEnvVar = "SBOT_AI_CHAT_GITHUB_TOKEN";

    // Limits & Timeouts
    private const int UpdateCheckIntervalHours = 24;
    private const int ManualUpdateCooldownSeconds = 15;
    private const int UpdateCheckTimeoutMs = 3000;
    private const int UpdateDownloadTimeoutMs = 10000;
    private const int MaxChatMessageLength = 490;
    private const int MaxAiResponseBytes = 512 * 1024;              // 512 KB
    private const int MaxReleaseJsonBytes = 512 * 1024;             // 512 KB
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

    // Thread-Safety & Cooldown State
    private static readonly object StateLock = new object();
    private static bool _requestInFlight = false;
    private static readonly Dictionary<string, DateTime> UserCooldownMap = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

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

            // Empty input -> show usage
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                SafeSendMessage(Msg("aiChatMsgUsage", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Check exact subcommands before treating input as an AI prompt
            if (TryHandleSubcommand(rawInput, lang, cfg, userName))
                return true;

            // Scheduled 24h update check (non-blocking relative to normal chat; max once per 24h)
            TryRunScheduledUpdateCheck(lang);

            // Kill-switch check
            if (!IsAiChatRuntimeEnabled(cfg.ConfigEnabled))
            {
                SafeSendMessage(Msg("aiChatMsgDisabled", lang).Replace("%user%", SanitizeUserName(userName)));
                return true;
            }

            // Defense-in-depth role check
            if (!HasAllowedRole(cfg.AllowedRoles))
            {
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
                SafeSendMessage(Msg("aiChatMsgGlobalCooldown", lang)
                    .Replace("%user%", SanitizeUserName(userName))
                    .Replace("%seconds%", remainingGlobal.ToString(CultureInfo.InvariantCulture)));
                return true;
            }

            if (remainingUser > 0)
            {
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

            // Perform HTTP AI call OUTSIDE StateLock
            string effectiveModel = cfg.Model;
            AiCallResult result = InvokeAiProvider(cfg, endpointUrl, apiKey, userName, prompt, historySnapshot);

            // Automatic fallback model on transient overload (503/502/504/529) or rate-limit/quota (429)
            if (!result.Success &&
                (result.RateLimited || result.ServiceUnavailable) &&
                !string.IsNullOrWhiteSpace(cfg.FallbackModel) &&
                !string.Equals(cfg.FallbackModel, cfg.Model, StringComparison.OrdinalIgnoreCase))
            {
                AiConfig fallbackCfg = CloneConfigWithModel(cfg, cfg.FallbackModel);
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
            if (!IsConfigBoolTrue("aiChatCheckForUpdates", VarCheckForUpdates, true))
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
                ParseUpdateDownloadFlags(rawInput, out bool forceDownload, out bool fullImport);
                HandleGetUpdateCommand(lang, forceDownload, fullImport);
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

            SetVar(VarLastManualUpdateIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));
            RunUpdateCheck(lang, isManualCommand: true);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in CheckUpdateManual: {SanitizeLogText(ex.Message)}");
        }
        return true;
    }

    // =========================================================================
    // ENTRY POINT 4: 1-Click Update Downloader (!aiGetUpdate [force] [full])
    // =========================================================================
    public bool DownloadUpdate()
    {
        try
        {
            string lang = GetLanguage();
            SyncSettingsFromArgs(lang);
            ParseUpdateDownloadFlags(GetArgString("rawInput"), out bool forceDownload, out bool fullImport);
            HandleGetUpdateCommand(lang, forceDownload, fullImport);
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Error in DownloadUpdate: {SanitizeLogText(ex.Message)}");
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

        // Multi-token update download subcommands: "!ai getupdate [force] [full]" or "!ai update get [force] [full]"
        if (first == "getupdate" && AreAllUpdateFlags(tokens, 1))
        {
            ParseUpdateDownloadFlags(trimmed, out bool forceDownload, out bool fullImport);
            HandleGetUpdateCommand(lang, forceDownload, fullImport);
            return true;
        }

        if (first == "update" && tokens.Length >= 2)
        {
            string second = tokens[1].ToLowerInvariant();
            if ((second == "get" || second == "getupdate" || second == "download") && AreAllUpdateFlags(tokens, 2))
            {
                ParseUpdateDownloadFlags(trimmed, out bool forceDownload, out bool fullImport);
                HandleGetUpdateCommand(lang, forceDownload, fullImport);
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
            if (p != "force" && p != "full" && p != "all" && p != "init" && p != "initial")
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
        string fileKey = ReadLocalSecretFile(GetApiKeyFilePath());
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
        string fileToken = ReadLocalSecretFile(GetGitHubTokenFilePath());
        if (!string.IsNullOrEmpty(fileToken))
            return fileToken;

        string envToken = GetEnvironmentVariableValue(GitHubTokenEnvVar);
        if (!string.IsNullOrEmpty(envToken))
            return envToken.Trim();

        return "";
    }

    private string ReadLocalSecretFile(string fullPath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
                return "";

            string[] lines = File.ReadAllLines(fullPath, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i] != null ? lines[i].Trim() : "";
                if (string.IsNullOrEmpty(line) || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                return line;
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Could not read local secret file: {SanitizeLogText(ex.Message)}");
        }
        return "";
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
        string provider = NormalizeProvider(GetConfigString("aiChatProvider", VarProvider, DefaultProvider));
        string model = GetConfigString("aiChatModel", VarModel, "");
        if (string.IsNullOrWhiteSpace(model))
            model = GetDefaultModelForProvider(provider);

        double temp = GetConfigDouble("aiChatTemperature", VarTemperature, 0.7, 0.0, 2.0);
        int maxTokens = GetConfigInt("aiChatMaxOutputTokens", VarMaxOutputTokens, 250, 16, MaxOutputTokensHardCap);
        int thinkingBudget = GetConfigInt("aiChatGeminiThinkingBudget", VarGeminiThinkingBudget, -1, -1, 24576);
        string memoryMode = NormalizeMemoryMode(GetConfigString("aiChatMemoryMode", VarMemoryMode, "channel"));
        int memoryTurns = GetConfigInt("aiChatMemoryTurns", VarMemoryTurns, 4, 0, MaxMemoryTurnsHardCap);
        int maxChatMessages = GetConfigInt("aiChatMaxChatMessages", VarMaxChatMessages, 1, 1, MaxChatMessagesHardCap);
        int timeoutSeconds = GetConfigInt("aiChatTimeoutSeconds", VarTimeoutSeconds, 20, 5, 60);
        int globalCd = GetConfigInt("aiChatGlobalCooldownSeconds", VarGlobalCooldownSeconds, 10, 0, 3600);
        int userCd = GetConfigInt("aiChatUserCooldownSeconds", VarUserCooldownSeconds, 30, 0, 3600);
        int maxDaily = GetConfigInt("aiChatMaxDailyRequests", VarMaxDailyRequests, 100, 0, 100000);
        int maxPrompt = GetConfigInt("aiChatMaxPromptLength", VarMaxPromptLength, 300, 20, MaxPromptLengthHardCap);

        return new AiConfig
        {
            Provider = provider,
            Model = model.Trim(),
            FallbackModel = GetConfigString("aiChatFallbackModel", VarFallbackModel, "").Trim(),
            ApiUrl = GetConfigString("aiChatApiUrl", VarApiUrl, "").Trim(),
            AllowInsecureLocalHttp = IsConfigBoolTrue("aiChatAllowInsecureLocalHttp", VarAllowInsecureLocalHttp, false),
            SystemPrompt = GetConfigString("aiChatSystemPrompt", VarSystemPrompt, DefaultSystemPrompt),
            Temperature = temp,
            MaxOutputTokens = maxTokens,
            GeminiThinkingBudget = thinkingBudget,
            MemoryMode = memoryMode,
            MemoryTurns = memoryTurns,
            MentionUser = IsConfigBoolTrue("aiChatMentionUser", VarMentionUser, true),
            StripMarkdown = IsConfigBoolTrue("aiChatStripMarkdown", VarStripMarkdown, true),
            MaxChatMessages = maxChatMessages,
            TimeoutSeconds = timeoutSeconds,
            ConfigEnabled = IsConfigBoolTrue("aiChatEnabled", VarEnabled, true),
            AllowedRoles = NormalizeAllowedRoles(GetConfigString("aiChatAllowedRoles", VarAllowedRoles, "everyone")),
            GlobalCooldownSeconds = globalCd,
            UserCooldownSeconds = userCd,
            ModBypassCooldown = IsConfigBoolTrue("aiChatModBypassCooldown", VarModBypassCooldown, true),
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
    // GITHUB UPDATE CHECKER & 1-CLICK SAFE CORE DOWNLOADER
    // =========================================================================
    private void ParseUpdateDownloadFlags(string rawInput, out bool forceDownload, out bool fullImport)
    {
        forceDownload = false;
        fullImport = false;
        if (string.IsNullOrWhiteSpace(rawInput)) return;
        string[] parts = rawInput.ToLowerInvariant().Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p == "force") forceDownload = true;
            else if (p == "full" || p == "all" || p == "init" || p == "initial") fullImport = true;
        }
    }

    private void HandleGetUpdateCommand(string lang, bool forceDownload, bool fullImport = false)
    {
        if (!HasBroadcasterPermission(out string userName))
        {
            SafeSendMessage(Msg("aiChatMsgUpdateDownloadDenied", lang).Replace("%user%", SanitizeUserName(userName)));
            return;
        }

        string cleanLatest = ScriptVersion;
        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn($"{LogTag} Update download aborted: could not query GitHub latest release.");
                SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");

            cleanLatest = NormalizeVersionString(tagName);
            if (!IsSafeTagName(tagName) || !IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"{LogTag} Update download aborted: invalid tag_name '{SanitizeLogText(tagName)}'.");
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", ScriptVersion)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarScriptVersion, ScriptVersion);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");
            SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

            if (!updateAvailable && !forceDownload)
            {
                SafeSendMessage(Msg("aiChatMsgUpdateUpToDate", lang)
                    .Replace("%currentVersion%", ScriptVersion)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%url%", releaseUrl));
                return;
            }

            // Default: Safe Core-Update (update.sb) preserving user Settings & Triggers.
            // Automatic fallback to import.sb if release lacks update.sb, or when 'full' is requested.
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
                CPH.LogError($"{LogTag} Failed to download {targetFileKind}.sb from {SanitizeLogText(rawUrl)}");
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            importContent = importContent.Trim();
            if (!ValidateStreamerBotImportPayload(importContent, out string validationError))
            {
                CPH.LogError($"{LogTag} Downloaded {targetFileKind}.sb failed integrity check: {SanitizeLogText(validationError)}");
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            EnsurePluginDirectoryAndReadmeLink();

            string updatesBaseDir = Path.GetFullPath(GetUpdateOutputDirectory());
            string versionDir = Path.GetFullPath(GetUpdateVersionDirectory(cleanLatest));
            string updatesBasePrefix = updatesBaseDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? updatesBaseDir
                : updatesBaseDir + Path.DirectorySeparatorChar;
            if (!versionDir.StartsWith(updatesBasePrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError($"{LogTag} Update download aborted: resolved version directory escaped updates directory.");
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            Directory.CreateDirectory(versionDir);
            string fileName = targetFileKind == "update" ? "update.sb" : "import.sb";
            string filePath = Path.GetFullPath(Path.Combine(versionDir, fileName));

            string expectedPrefix = versionDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? versionDir
                : versionDir + Path.DirectorySeparatorChar;
            if (!filePath.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                CPH.LogError($"{LogTag} Update download aborted: resolved path escaped version directory.");
                SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                    .Replace("%latestVersion%", cleanLatest)
                    .Replace("%currentVersion%", ScriptVersion));
                return;
            }

            File.WriteAllText(filePath, importContent, Encoding.ASCII);

            bool copiedToClipboard = TryCopyToClipboard(importContent);
            CPH.LogInfo($"{LogTag} Downloaded v{cleanLatest} {targetFileKind}.sb to '{SanitizeLogText(filePath)}' (clipboard: {copiedToClipboard}).");

            string templateKey = copiedToClipboard ? "aiChatMsgUpdateDownloadSuccess" : "aiChatMsgUpdateDownloadFileOnly";
            SafeSendMessage(Msg(templateKey, lang)
                .Replace("%latestVersion%", cleanLatest)
                .Replace("%currentVersion%", ScriptVersion)
                .Replace("%filePath%", FormatChatSafePath(filePath, false))
                .Replace("%url%", releaseUrl));
        }
        catch (Exception ex)
        {
            CPH.LogError($"{LogTag} Update download error: {SanitizeLogText(ex.Message)}");
            SafeSendMessage(Msg("aiChatMsgUpdateDownloadFailed", lang)
                .Replace("%latestVersion%", cleanLatest)
                .Replace("%currentVersion%", ScriptVersion));
        }
    }

    private void TryRunScheduledUpdateCheck(string lang)
    {
        try
        {
            if (!IsConfigBoolTrue("aiChatCheckForUpdates", VarCheckForUpdates, true))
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

    private void RunUpdateCheck(string lang, bool isManualCommand)
    {
        SetVar(VarScriptVersion, ScriptVersion);
        SetVar(VarLastUpdateCheckIso, GetUtcNow().ToString("o", CultureInfo.InvariantCulture));

        try
        {
            string json = FetchLatestReleaseJson(GitHubLatestReleaseUrl, UpdateCheckTimeoutMs);
            if (string.IsNullOrEmpty(json))
            {
                CPH.LogWarn($"{LogTag} Update check failed (no response). Current: v{ScriptVersion}");
                if (isManualCommand)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            JObject obj = JObject.Parse(json);
            string tagName = obj["tag_name"] != null ? obj["tag_name"].ToString().Trim() : "";
            string releaseUrl = ValidateReleaseUrl(obj["html_url"] != null ? obj["html_url"].ToString().Trim() : "");
            string cleanLatest = NormalizeVersionString(tagName);

            if (!IsSafeCleanVersion(cleanLatest))
            {
                CPH.LogWarn($"{LogTag} Invalid tag_name '{SanitizeLogText(tagName)}'.");
                if (isManualCommand)
                    SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
                return;
            }

            bool updateAvailable = IsNewerVersion(ScriptVersion, cleanLatest);
            SetVar(VarLatestVersion, cleanLatest);
            SetVar(VarUpdateAvailable, updateAvailable ? "true" : "false");

            if (updateAvailable)
            {
                CPH.LogWarn($"{LogTag} Update available! Current: v{ScriptVersion} -> Latest: v{cleanLatest} | {releaseUrl}");
                if (isManualCommand || IsConfigBoolTrue("aiChatUpdateNotifyChat", VarUpdateNotifyChat, true))
                {
                    SafeSendMessage(Msg("aiChatMsgUpdateAvailable", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
            else
            {
                CPH.LogInfo($"{LogTag} Up to date (v{ScriptVersion}, latest: v{cleanLatest}).");
                if (isManualCommand)
                {
                    SafeSendMessage(Msg("aiChatMsgUpdateUpToDate", lang)
                        .Replace("%currentVersion%", ScriptVersion)
                        .Replace("%latestVersion%", cleanLatest)
                        .Replace("%url%", releaseUrl));
                }
            }
        }
        catch (Exception ex)
        {
            CPH.LogWarn($"{LogTag} Update check failed: {SanitizeLogText(ex.Message)}");
            if (isManualCommand)
                SafeSendMessage(Msg("aiChatMsgUpdateCheckFailed", lang).Replace("%currentVersion%", ScriptVersion));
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

    protected virtual string GetPluginRootDirectory()
    {
        return Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, PluginsRootFolderName), GitHubRepoName);
    }

    protected virtual string GetUpdateOutputDirectory()
    {
        return Path.Combine(GetPluginRootDirectory(), PluginUpdatesFolderName);
    }

    protected virtual string GetUpdateVersionDirectory(string cleanVersion)
    {
        return Path.Combine(Path.Combine(GetUpdateOutputDirectory(), PluginUpdatesVersionFolderName), cleanVersion);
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
            string baseDirRaw = AppDomain.CurrentDomain.BaseDirectory;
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
        string saved = GetGlobalStringPreserveSpaces(globalKey);
        return !string.IsNullOrEmpty(saved) ? saved : defaultValue;
    }

    private bool IsConfigBoolTrue(string argKey, string globalKey, bool defaultValue)
    {
        if (CPH.TryGetArg(argKey, out object obj) && obj != null)
            return ParseBoolString(obj.ToString(), defaultValue);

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
    // MULTILINGUAL SYSTEM (8 LANGUAGES + CUSTOM)
    // =========================================================================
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
        string globalLang = GetGlobalStringRaw(VarLanguage);
        return !string.IsNullOrEmpty(globalLang) ? NormalizeLanguage(globalLang) : "de";
    }

    private string NormalizeLanguage(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "de";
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
            default: return "de";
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
            string savedVal = GetGlobalStringPreserveSpaces(GlobalPrefix + key);
            if (!string.IsNullOrEmpty(savedVal))
                return savedVal;

            return GetBuiltInMessage(key, "de");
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
}
