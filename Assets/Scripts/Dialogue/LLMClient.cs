using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Which AI service to talk to. Pick it on the NPCChat component in the Inspector.
/// GeminiProxy = your own Cloudflare Worker that holds the key (needed for WebGL / web builds).
/// </summary>
public enum LLMProvider { Gemini, OpenAI, Claude, GeminiProxy }

/// <summary>One line of the conversation. role is "user" (the player) or "assistant" (the NPC).</summary>
[Serializable]
public class ChatMessage
{
    public string role;
    public string content;

    public ChatMessage() { }
    public ChatMessage(string role, string content) { this.role = role; this.content = content; }
}

/// <summary>
/// Sends a conversation to OpenAI or Claude and hands back the NPC's reply.
/// Usage: StartCoroutine(LLMClient.SendChat(...)).
///
/// The API key is NOT stored in the project. It is read from Secrets/api_keys.json,
/// a folder that sits next to the Assets folder (in the editor) or next to the .exe (in a build).
/// Environment variables GEMINI_API_KEY / OPENAI_API_KEY / ANTHROPIC_API_KEY also work.
/// </summary>
public static class LLMClient
{
    const string GeminiUrl = "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions";
    const string OpenAIUrl = "https://api.openai.com/v1/chat/completions";
    const string ClaudeUrl = "https://api.anthropic.com/v1/messages";
    const string ClaudeApiVersion = "2023-06-01";
    const string KeysFileName = "api_keys.json";

    // ---------- API key loading ----------

    [Serializable]
    class KeysFile
    {
        public string gemini_api_key;
        public string openai_api_key;
        public string anthropic_api_key;
    }

    static KeysFile keys;
    static string loadedFrom;

    /// <summary>Plain-English reason the last key lookup failed (shown in the editor), or null.</summary>
    public static string LastKeyProblem { get; private set; }

    /// <summary>Returns the key for this provider, or null if none was found (see LastKeyProblem).</summary>
    public static string GetApiKey(LLMProvider provider)
    {
        string fieldName =
            provider == LLMProvider.Gemini ? "gemini_api_key" :
            provider == LLMProvider.OpenAI ? "openai_api_key" : "anthropic_api_key";

        // Re-read the file whenever the key is missing, so fixing the file works without restarting Unity.
        if (!IsRealKey(FieldFor(keys, provider))) LoadKeys();

        string fromFile = FieldFor(keys, provider);
        if (IsRealKey(fromFile))
        {
            LastKeyProblem = null;
            return fromFile.Trim();
        }

        string fromEnv = Environment.GetEnvironmentVariable(fieldName.Replace("_api_key", "").ToUpperInvariant() + "_API_KEY");
        if (IsRealKey(fromEnv))
        {
            LastKeyProblem = null;
            return fromEnv.Trim();
        }

        if (keys != null)
            LastKeyProblem = $"Found {loadedFrom}, but \"{fieldName}\" is empty or still says PASTE... " +
                             "Put your key between the quotes on that line.";
        return null;
    }

    static string FieldFor(KeysFile k, LLMProvider provider) =>
        k == null ? null :
        provider == LLMProvider.Gemini ? k.gemini_api_key :
        provider == LLMProvider.OpenAI ? k.openai_api_key :
        k.anthropic_api_key;

    static bool IsRealKey(string k) =>
        !string.IsNullOrWhiteSpace(k) && !k.Trim().StartsWith("PASTE", StringComparison.OrdinalIgnoreCase);

    static void LoadKeys()
    {
        keys = null;
        loadedFrom = null;
        LastKeyProblem = null;

        // Editor: dataPath = <Project>/Assets   -> parent = <Project>
        // Build:  dataPath = <Build>/<Game>_Data -> parent = <Build> (the folder with the .exe)
        string root = Directory.GetParent(Application.dataPath).FullName;
        string secrets = Path.Combine(root, "Secrets");

        // Exact name first, then anything starting with "api_keys" (catches api_keys.json.txt and similar).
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
                    .Replace('\u201C', '"').Replace('\u201D', '"')    // Mac "smart" quotes -> normal quotes
                    .Replace('\u2018', '\'').Replace('\u2019', '\'')
                    .Trim('\uFEFF', ' ', '\n', '\r', '\t');

                if (text.StartsWith("{\\rtf"))
                {
                    LastKeyProblem = $"{path} was saved as Rich Text. Open it in TextEdit, choose " +
                                     "Format > Make Plain Text, fix the quotes, and save.";
                    continue;
                }

                var parsed = JsonUtility.FromJson<KeysFile>(text);
                if (parsed == null) throw new Exception("the file is empty");

                // Remember the first readable file; keep looking if it only has placeholders.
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

        if (keys != null) return; // found a file, but its keys are placeholders; GetApiKey explains

        if (LastKeyProblem == null)
        {
            if (!Directory.Exists(secrets))
                LastKeyProblem = $"No Secrets folder at {secrets}";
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

    // ---------- Request / response shapes (field names must match the APIs exactly) ----------

    [Serializable] class OpenAIRequest
    {
        public string model;
        public int max_completion_tokens;
        public List<ChatMessage> messages;
    }
    // Gemini's OpenAI-compatible endpoint: same reply shape as OpenAI, slightly different request.
    [Serializable] class GeminiRequest
    {
        public string model;
        public int max_tokens;
        public string reasoning_effort; // "low" keeps replies quick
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

    // ---------- The call ----------

    /// <summary>
    /// Sends the system prompt plus the conversation so far. history must start with a "user"
    /// message and alternate user/assistant. Calls onSuccess(replyText) or onError(reason).
    /// </summary>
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
            // The proxy holds the key, so the game never needs one (and never reads the Secrets folder).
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

        if (provider == LLMProvider.Gemini || provider == LLMProvider.GeminiProxy)
        {
            // Gemini (OpenAI-compatible format) takes the system prompt as the first message.
            // The proxy accepts the same body and forwards it with the key added.
            var messages = new List<ChatMessage> { new ChatMessage("system", systemPrompt) };
            messages.AddRange(history);
            url = provider == LLMProvider.GeminiProxy ? proxyUrl.Trim() : GeminiUrl;
            json = JsonUtility.ToJson(new GeminiRequest
            {
                model = model,
                // Gemini counts its hidden "thinking" toward this limit, so give it room.
                // Reply length is still kept short by the system prompt.
                max_tokens = Mathf.Max(maxTokens, 2048),
                reasoning_effort = "low",
                messages = messages
            });
        }
        else if (provider == LLMProvider.OpenAI)
        {
            // OpenAI takes the system prompt as the first message.
            var messages = new List<ChatMessage> { new ChatMessage("system", systemPrompt) };
            messages.AddRange(history);
            url = OpenAIUrl;
            json = JsonUtility.ToJson(new OpenAIRequest
            {
                model = model,
                max_completion_tokens = maxTokens,
                messages = messages
            });
        }
        else
        {
            // Claude takes the system prompt as its own field.
            url = ClaudeUrl;
            json = JsonUtility.ToJson(new ClaudeRequest
            {
                model = model,
                max_tokens = maxTokens,
                system = systemPrompt,
                messages = history
            });
        }

        using (var request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
#if !UNITY_WEBGL || UNITY_EDITOR
            request.timeout = timeoutSeconds; // not supported in WebGL builds; the browser handles it
#endif
            request.SetRequestHeader("Content-Type", "application/json");

            if (provider == LLMProvider.GeminiProxy)
            {
                // No key: the Worker adds it on the server.
            }
            else if (provider != LLMProvider.Claude) // Gemini and OpenAI use the same header
            {
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);
            }
            else
            {
                request.SetRequestHeader("x-api-key", apiKey);
                request.SetRequestHeader("anthropic-version", ClaudeApiVersion);
            }

            yield return request.SendWebRequest();

            string body = request.downloadHandler != null ? request.downloadHandler.text : "";

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(DescribeError(request.responseCode, request.error, body));
                yield break;
            }

            string reply = null;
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
            // Gemini sometimes wraps its error in a list: [ { "error": ... } ]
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
            case 404: hint = "Model name not found. Check the model field on the booth."; break;
            case 429: hint = "Too many requests (free-tier limit) or out of credits. Wait a minute and try again."; break;
            default:  hint = code >= 500 ? "The AI service had a problem. Try again later." : "Request failed."; break;
        }

        return $"HTTP {code}: {hint} {apiMessage ?? unityError}";
    }
}