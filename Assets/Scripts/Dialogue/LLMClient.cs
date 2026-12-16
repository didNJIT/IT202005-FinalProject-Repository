using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public enum LLMProvider { Gemini, OpenAI, Claude, GeminiProxy }

[Serializable]
public class ChatMessage
{
    public string role;
    public string content;

    public ChatMessage() { }
    public ChatMessage(string role, string content) { this.role = role; this.content = content; }
}

public static class LLMClient
{
    const string GeminiUrl = "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";
    const string OpenAIUrl = "https://api.openai.com/v1/chat/completions";
    const string ClaudeUrl = "https://api.anthropic.com/v1/messages";
    const string ClaudeApiVersion = "2023-06-01";
    const string KeysFileName = "api_keys.json";

    [Serializable]
    class KeysFile
    {
        public string gemini_api_key;
        public string openai_api_key;
        public string anthropic_api_key;
    }

    static KeysFile keys;
    static string loadedFrom;

    public static string LastKeyProblem { get; private set; }

    public static string GetApiKey(LLMProvider provider)
    {
        if (provider == LLMProvider.GeminiProxy) return null;

        if (!IsRealKey(KeyFromFile(provider))) LoadKeys();

        string fromFile = KeyFromFile(provider);
        if (IsRealKey(fromFile))
        {
            LastKeyProblem = null;
            return fromFile.Trim();
        }

        string fromEnv = Environment.GetEnvironmentVariable(EnvVarName(provider));
        if (IsRealKey(fromEnv))
        {
            LastKeyProblem = null;
            return fromEnv.Trim();
        }

        if (keys != null)
            LastKeyProblem = $"Found {loadedFrom}, but \"{FileFieldName(provider)}\" is empty or still says PASTE... " +
                             "Put your key between the quotes on that line.";
        return null;
    }

    static string KeyFromFile(LLMProvider provider)
    {
        if (keys == null) return null;
        switch (provider)
        {
            case LLMProvider.Gemini: return keys.gemini_api_key;
            case LLMProvider.OpenAI: return keys.openai_api_key;
            case LLMProvider.Claude: return keys.anthropic_api_key;
            default: return null;
        }
    }

    static string FileFieldName(LLMProvider provider) =>
        provider == LLMProvider.Gemini ? "gemini_api_key" :
        provider == LLMProvider.OpenAI ? "openai_api_key" : "anthropic_api_key";

    static string EnvVarName(LLMProvider provider) => FileFieldName(provider).ToUpperInvariant();

    static bool IsRealKey(string k) =>
        !string.IsNullOrWhiteSpace(k) && !k.Trim().StartsWith("PASTE", StringComparison.OrdinalIgnoreCase);

    static void LoadKeys()
    {
        keys = null;
        loadedFrom = null;
        LastKeyProblem = null;

        string root = Directory.GetParent(Application.dataPath).FullName;
        string secrets = Path.Combine(root, "Secrets");

        var candidates = new List<string> { Path.Combine(secrets, KeysFileName), Path.Combine(root, KeysFileName) };
        if (Directory.Exists(secrets))
            foreach (string f in Directory.GetFiles(secrets, "api_keys*"))
                if (!candidates.Contains(f)) candidates.Add(f);

        foreach (string path in candidates)
        {
            if (!File.Exists(path)) continue;
            try
            {
                string text = File.ReadAllText(path)
                    .Replace('“', '"').Replace('”', '"')
                    .Replace('‘', '\'').Replace('’', '\'')
                    .Trim('﻿', ' ', '\n', '\r', '\t');

                if (text.StartsWith("{\\rtf"))
                {
                    LastKeyProblem = $"{path} was saved as Rich Text. Open it in TextEdit, choose " +
                                     "Format > Make Plain Text, fix the quotes, and save.";
                    continue;
                }

                var parsed = JsonUtility.FromJson<KeysFile>(text);
                if (parsed == null) throw new Exception("the file is empty");

                if (keys == null)
                {
                    keys = parsed;
                    loadedFrom = path;
                }
                if (IsRealKey(parsed.gemini_api_key) || IsRealKey(parsed.openai_api_key) || IsRealKey(parsed.anthropic_api_key))
                {
                    keys = parsed;
                    loadedFrom = path;
                    Debug.Log($"[LLMClient] Loaded API keys from {path}");
                    return;
                }
            }
            catch (Exception e)
            {
                LastKeyProblem = $"Couldn't read {path} ({e.Message}). Check that every line except the last " +
                                 "ends with a comma and every value is in straight double quotes.";
            }
        }

        if (keys != null) return;

        if (LastKeyProblem == null)
        {
            if (!Directory.Exists(secrets))
            {
                LastKeyProblem = $"No Secrets folder at {secrets}";
            }
            else
            {
                var names = new List<string>();
                foreach (string f in Directory.GetFiles(secrets)) names.Add(Path.GetFileName(f));
                LastKeyProblem = $"No {KeysFileName} in {secrets}. Files there: " +
                                 (names.Count == 0 ? "(none)" : string.Join(", ", names));
            }
        }
        Debug.LogWarning("[LLMClient] " + LastKeyProblem);
    }

    [Serializable] class OpenAIRequest
    {
        public string model;
        public int max_completion_tokens;
        public List<ChatMessage> messages;
    }

    [Serializable] class GeminiRequest
    {
        public string model;
        public int max_tokens;
        public string reasoning_effort;
        public List<ChatMessage> messages;
    }

    [Serializable] class OpenAIResponse { public List<OpenAIChoice> choices; }
    [Serializable] class OpenAIChoice { public ChatMessage message; }

    [Serializable] class ClaudeRequest
    {
        public string model;
        public int max_tokens;
        public string system;
        public List<ChatMessage> messages;
    }
    [Serializable] class ClaudeResponse { public List<ClaudeBlock> content; }
    [Serializable] class ClaudeBlock { public string type; public string text; }

    [Serializable] class ErrorResponse { public ErrorBody error; }
    [Serializable] class ErrorBody { public string type; public string message; }

    public static IEnumerator SendChat(
        LLMProvider provider,
        string model,
        string systemPrompt,
        List<ChatMessage> history,
        int maxTokens,
        int timeoutSeconds,
        Action<string> onSuccess,
        Action<string> onError,
        string proxyUrl = null)
    {
        string apiKey = null;
        if (provider == LLMProvider.GeminiProxy)
        {
            if (string.IsNullOrWhiteSpace(proxyUrl))
            {
                onError?.Invoke("Provider is Gemini Proxy but Proxy Url is empty. Paste your Worker URL on the NPC.");
                yield break;
            }
        }
        else
        {
            apiKey = GetApiKey(provider);
            if (apiKey == null)
            {
                onError?.Invoke($"No API key for {provider}. {LastKeyProblem}");
                yield break;
            }
        }

        string url;
        string json;

        switch (provider)
        {
            case LLMProvider.Gemini:
            case LLMProvider.GeminiProxy:
                url = provider == LLMProvider.GeminiProxy ? proxyUrl.Trim() : GeminiUrl;
                json = JsonUtility.ToJson(new GeminiRequest
                {
                    model = model,
                    max_tokens = Mathf.Max(maxTokens, 2048),
                    reasoning_effort = "low",
                    messages = WithSystemMessage(systemPrompt, history)
                });
                break;

            case LLMProvider.OpenAI:
                url = OpenAIUrl;
                json = JsonUtility.ToJson(new OpenAIRequest
                {
                    model = model,
                    max_completion_tokens = maxTokens,
                    messages = WithSystemMessage(systemPrompt, history)
                });
                break;

            default:
                url = ClaudeUrl;
                json = JsonUtility.ToJson(new ClaudeRequest
                {
                    model = model,
                    max_tokens = maxTokens,
                    system = systemPrompt,
                    messages = history
                });
                break;
        }

        using (var request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
#if !UNITY_WEBGL || UNITY_EDITOR
            request.timeout = timeoutSeconds;
#endif
            request.SetRequestHeader("Content-Type", "application/json");
            AddAuthHeaders(request, provider, apiKey);

            yield return request.SendWebRequest();

            string body = request.downloadHandler != null ? request.downloadHandler.text : "";

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(DescribeError(request.responseCode, request.error, body));
                yield break;
            }

            string reply;
            try
            {
                reply = provider == LLMProvider.Claude ? ParseClaude(body) : ParseOpenAI(body);
            }
            catch (Exception e)
            {
                onError?.Invoke("Could not read the reply: " + e.Message);
                yield break;
            }

            if (string.IsNullOrWhiteSpace(reply))
                onError?.Invoke("The reply was empty. Try raising Max Reply Tokens. Raw: " + body);
            else
                onSuccess?.Invoke(reply.Trim());
        }
    }

    static List<ChatMessage> WithSystemMessage(string systemPrompt, List<ChatMessage> history)
    {
        var messages = new List<ChatMessage> { new ChatMessage("system", systemPrompt) };
        messages.AddRange(history);
        return messages;
    }

    static void AddAuthHeaders(UnityWebRequest request, LLMProvider provider, string apiKey)
    {
        switch (provider)
        {
            case LLMProvider.GeminiProxy:
                break;
            case LLMProvider.Claude:
                request.SetRequestHeader("x-api-key", apiKey);
                request.SetRequestHeader("anthropic-version", ClaudeApiVersion);
                break;
            default:
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);
                break;
        }
    }

    static string ParseOpenAI(string body)
    {
        var r = JsonUtility.FromJson<OpenAIResponse>(body);
        if (r?.choices == null || r.choices.Count == 0) return null;
        return r.choices[0].message?.content;
    }

    static string ParseClaude(string body)
    {
        var r = JsonUtility.FromJson<ClaudeResponse>(body);
        if (r?.content == null) return null;
        var sb = new StringBuilder();
        foreach (var block in r.content)
            if (block.type == "text") sb.Append(block.text);
        return sb.ToString();
    }

    static string DescribeError(long code, string unityError, string body)
    {
        string apiMessage = null;
        try
        {
            string trimmed = (body ?? "").Trim();
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            apiMessage = JsonUtility.FromJson<ErrorResponse>(trimmed)?.error?.message;
        }
        catch { }

        string hint;
        switch (code)
        {
            case 0:   hint = "No connection (offline, firewall, timeout, or blocked by the browser's CORS rules)."; break;
            case 400: hint = "Bad request (often a wrong model name or setting)."; break;
            case 401: hint = "API key is wrong or was revoked."; break;
            case 403: hint = "This key is not allowed to use this model."; break;
            case 404: hint = "Model name not found. Check the model field on the NPC."; break;
            case 429: hint = "Too many requests (free-tier limit) or out of credits. Wait a minute and try again."; break;
            default:  hint = code >= 500 ? "The AI service had a problem. Try again later." : "Request failed."; break;
        }

        return $"HTTP {code}: {hint} {apiMessage ?? unityError}";
    }
}