using System.Collections;
using System.Net.Http.Headers;
using System.Text;
using PluginConfig.API;
using PluginConfig.API.Decorators;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PluginConfig.API.Fields;
using UKEnemyIdentifier.Components;
using UnityEngine;
using System.Reflection;
using System.IO;
using System.Linq;

namespace AIRoastMod
{
    [BepInPlugin(
        "xblake_2012x.ultrakill.airoasting",
        "Discord AI Roast",
        "1.1.1"
    )]
    [BepInDependency(
        "dev.flazhik.ukenemyidentifier"
    )]
    [BepInDependency(
        "com.eternalUnion.pluginConfigurator"
    )]
    public class BlakeAIRoast : BaseUnityPlugin
    {
        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private bool requestInProgress;

        private PluginConfigurator config = null!;
        private StringField ApiKey = null!;
        private StringField WebhookURL = null!;
        private StringField ModelName = null!;
        private StringField PromptAddition = null!;
        private BoolField IncludeSS = null!;
        private BoolField Profanity = null!;
        private BoolField GiveKiller = null!;
        private BoolField GiveLevel = null!;
        private BoolField GiveDeathStreak = null!;
        private BoolField GiveHighestDeathStreak = null!;
        private BoolField GiveSessionLength = null!;
        private BoolField GiveSessionDeathCount = null!;
        private BoolField GiveCommonKiller = null!;
        private BoolField GiveEnemyThreats = null!;
        private ConfigPanel PromptConfig = null!;
        private ConfigPanel AdvancedConfig = null!;
        private string SecretsLocation = Path.Combine(Paths.GameRootPath,"Saves","DiscordRoast");
        
        private EnemyIdentifierManager enemyManager = null!;
        private EnemyIdentifierManager.PlayerHurtEventDelegate hurtEventHandler = null!;
        
        private int DeathStreak = 0;
        private int HighestDeathStreakThisSession = 0;
        private string? LastDeathLevel = "None";
        
        private DateTime SessionStart = DateTime.Now;
        private int SessionDeathCount = 0;
        private List<string> EnemyDeaths = new List<string>();
        private EnumField<RoastLevels> RoastLevel = null!;
        
        
        
        private static readonly Dictionary<string, string> levelNames = new Dictionary<string, string>()
            {
                // Prelude
                { "Level 0-1", "INTO THE FIRE" },
                { "Level 0-2", "THE MEATGRINDER" },
                { "Level 0-3", "DOUBLE DOWN" },
                { "Level 0-4", "A ONE-MACHINE ARMY" },
                { "Level 0-5", "CERBERUS" },
                
                { "Level 0-S", "SOMETHING WICKED" },

                // Act I
                { "Level 1-1", "HEART OF THE SUNRISE" },
                { "Level 1-2", "THE BURNING WORLD" },
                { "Level 1-3", "HALLS OF SACRED REMAINS" },
                { "Level 1-4", "CLAIR DE LUNE" },
                
                { "Level 1-S", "THE WITLESS" },

                { "Level 2-1", "BRIDGEBURNER" },
                { "Level 2-2", "DEATH AT 20,000 VOLTS" },
                { "Level 2-3", "SHEER HEART ATTACK" },
                { "Level 2-4", "COURT OF THE CORPSE KING" },
                
                { "Level 2-S", "ALL-IMPERFECT LOVE SONG" },

                { "Level 3-1", "BELLY OF THE BEAST" },
                { "Level 3-2", "IN THE FLESH" },

                // Act II
                { "Level 4-1", "SLAVES TO POWER" },
                { "Level 4-2", "GOD DAMN THE SUN" },
                { "Level 4-3", "A SHOT IN THE DARK" },
                { "Level 4-4", "CLAIR DE SOLEIL" },

                { "Level 4-S", "CLASH OF THE BRANDICOOT" },
                
                { "Level 5-1", "IN THE WAKE OF POSEIDON" },
                { "Level 5-2", "WAVES OF THE STARLESS SEA" },
                { "Level 5-3", "SHIP OF FOOLS" },
                { "Level 5-4", "LEVIATHAN" },
                
                { "Level 5-S", "I ONLY SAY MORNING" },

                { "Level 6-1", "CRY FOR THE WEEPER" },
                { "Level 6-2", "AESTHETICS OF HATE" },

                // Act III
                { "Level 7-1", "GARDEN OF FORKING PATHS" },
                { "Level 7-2", "LIGHT UP THE NIGHT" },
                { "Level 7-3", "NO SOUND, NO MEMORY" },
                { "Level 7-4", "...LIKE ANTENNAS TO HEAVEN" },
                
                { "Level 7-S", "HELL BATH NO FURY" },

                { "Level 8-1", "HURTBREAK WONDERLAND" },
                { "Level 8-2", "THROUGH THE MIRROR" },
                { "Level 8-3", "DISINTEGRATION LOOP" },
                { "Level 8-4", "FINAL FLIGHT" },
                
                { "Level 8-S", "???" },

                // Prime Sanctuaries
                { "Level P-1", "SOUL SURVIVOR" },
                { "Level P-2", "WAIT OF THE WORLD" },
                { "Level P-3", "???" }
            };
        
        
        enum RoastLevels
        {
            Diabolical,
            Normal,
            Baby
        }

        private void Awake()
        {
            config = PluginConfigurator.Create("Discord Roast", "xblake_2012x.ultrakill.airoasting");
            
            string modFolder = Path.GetDirectoryName(this.GetType().Assembly.Location);
            string iconPath = Path.Combine(modFolder, "icon.png");

            if (File.Exists(iconPath))
            {
                config.SetIconWithURL(iconPath);
            }
            
            AdvancedConfig = new ConfigPanel(config.rootPanel, "Advanced", "advanced");
            PromptConfig = new ConfigPanel(config.rootPanel, "Prompt Configuration", "promptpanel");
            
            // Advanced Shit
            ConfigHeader AdvancedHeader = new ConfigHeader(AdvancedConfig, "AI and Webhook");
            ApiKey = new StringField(AdvancedConfig, "API Key", "apikey", "", true, false);
            WebhookURL = new StringField(AdvancedConfig, "WebHook", "webhook", "", true, false);
            ModelName = new StringField(AdvancedConfig, "Model", "model", "openai/gpt-oss-120b");
            
            // Prompt Config
            ConfigHeader GeneralPromptConfig = new ConfigHeader(PromptConfig, "General");
            PromptAddition = new StringField(PromptConfig, "Prompt Additions", "prompt", "", true);
            Profanity = new BoolField(PromptConfig, "Allow the AI to swear", "profanity", false);
            RoastLevel = new EnumField<RoastLevels>(PromptConfig, "Roast Level", "roastLevel", RoastLevels.Normal);
            
            ConfigHeader RARPromptConfig = new ConfigHeader(PromptConfig, "Response and Rules");
            GiveKiller = new BoolField(PromptConfig, "Share killer", "killer", true);
            GiveCommonKiller = new BoolField(PromptConfig, "Share Most Common Killer", "commonKiller", true);
            GiveDeathStreak = new BoolField(PromptConfig, "Share Death Streak", "deathStreak", true);
            GiveHighestDeathStreak = new BoolField(PromptConfig, "Share Highest Death Streak", "highestDeathStreak", true);
            GiveSessionDeathCount = new BoolField(PromptConfig, "Share Total Session Death Count", "sessionDeathCount", true);
            GiveSessionLength = new BoolField(PromptConfig, "Share Session Length", "sessionLength", true);
            GiveLevel = new BoolField(PromptConfig, "Share Level", "level", true); 
            
            ConfigHeader GCPromptConfig = new ConfigHeader(PromptConfig, "Game Context");
            GiveEnemyThreats = new BoolField(PromptConfig, "Share Enemy Threat List", "threatList", true);
            
            // Root
            IncludeSS = new BoolField(config.rootPanel, "Include Screenshot In Discord Message", "screenshot", true);
            
            
            ApiKey.postValueChangeEvent += (_) =>
            {
                SaveSecrets();
            };
            WebhookURL.postValueChangeEvent += (_) =>
            {
                SaveSecrets();
            };

            try
            {
                var secrets = LoadSecrets();

                ApiKey.value = secrets.API;
                WebhookURL.value = secrets.Webhook;
            }
            catch (Exception exception)
            {
                Logger.LogWarning("Error while loading API key and webhook, this is likely a first start with the mod, leaving values as default");
                Logger.LogWarning($"{exception}");
            }
        }
        
        private void OnDestroy()
        {
            if (enemyManager != null && hurtEventHandler != null)
            {
                enemyManager.OnPlayerHurt -= hurtEventHandler;
            }
        }
        
        private APIStorage LoadSecrets()
        {
            Directory.CreateDirectory(SecretsLocation);

            string secretsFile = Path.Combine(
                SecretsLocation,
                ".secrets.json"
            );

            if (!File.Exists(secretsFile))
            {
                return new APIStorage { API = "", Webhook = "" };
            }

            string jsonString =
                File.ReadAllText(secretsFile);

            return JsonConvert.DeserializeObject<APIStorage>(
                jsonString
            ) ?? new APIStorage
            {
                API = "",
                Webhook = ""
            };
        }
        
        public class APIStorage
        {
            public string API { get; set; } = null!;

            public string Webhook { get; set; } = null!;
        }

        private void SaveSecrets()
        {
            if (!Directory.Exists(SecretsLocation))
            {
                Directory.CreateDirectory(SecretsLocation);
            }

            string secretsFile =
                Path.Combine(
                    SecretsLocation,
                    ".secrets.json"
                );
            var APIStorageVar = new APIStorage { API = ApiKey?.value ?? "", Webhook = WebhookURL?.value ?? "" };
            string jsonString = JsonConvert.SerializeObject(APIStorageVar, Formatting.Indented);
            
            File.WriteAllText(secretsFile, jsonString);
        }
        
        private string detectProvider(string key)
        {
            if (key.StartsWith("AIza")) return "Gemini";
            if (key.StartsWith("gsk_")) return "Groq";
            if (key.StartsWith("xai-")) return "Grok";
            if (key.StartsWith("sk-ant-") || key.StartsWith("claude-")) return "Claude";
            if (key.StartsWith("sk-")) return "OpenAI";
            return "Unknown";
        }

        private async Task ProcessDeathAsync(
            string killer,
            byte[]? pngBytes
        )
        {
            try
            {
                string LevelName = GetFullLevelName();
                if (LevelName != LastDeathLevel)
                {
                    DeathStreak = 1;
                }
                else
                {
                    DeathStreak++;
                }
                
                HighestDeathStreakThisSession =
                    Math.Max(
                        HighestDeathStreakThisSession,
                        DeathStreak
                    );
                
                SessionDeathCount++;
                EnemyDeaths.Add(killer ?? "Unknown");
                LastDeathLevel = LevelName;
                
                string roast =
                    await GenerateRoastAsync(killer ?? "Unknown", LevelName, DeathStreak);

                Logger.LogInfo($"AI ROAST: {roast}");

                await SendWebhookAsync(
                    roast,
                    pngBytes
                );
            }
            catch (Exception exception)
            {
                Logger.LogError(
                    $"Death processing failed: {exception}"
                );
            }
            finally
            {
                requestInProgress = false;
            }
        }
        
        public string GetFullLevelName()
        {
            var customMap = GameObject.FindObjectOfType<MapInfo>();
            if (customMap != null && !string.IsNullOrEmpty(customMap.levelName))
            {
                return customMap.levelName;
            }

            string sceneAbbreviation = SceneHelper.CurrentScene;

            if (string.IsNullOrEmpty(sceneAbbreviation)) return "Unknown Level";

            if (sceneAbbreviation == "Main Menu") return "Main Menu";
            if (sceneAbbreviation == "Endless") return "The Cyber Grind";
            if (sceneAbbreviation == "uk_construct") return "The Sandbox";

            if (levelNames.TryGetValue(sceneAbbreviation, out string subTitle))
            {
                return $"{sceneAbbreviation} // {subTitle}";
            }

            return sceneAbbreviation;
        }

        private IEnumerator Start()
        {

            Logger.LogInfo("Discord AI Roast loaded.");

            while (EnemyIdentifierManager.Instance == null)
            {
                yield return null;
            }

            Logger.LogInfo("UKEnemyIdentifier found. Registering event.");
            
            enemyManager = EnemyIdentifierManager.Instance;
            
            hurtEventHandler = hurtEvent =>
            {
                if (hurtEvent.EnemyId != null)
                {
                    Logger.LogInfo(
                        $"Player got hurt by {hurtEvent.EnemyId.FullName}"
                    );
                }

                Logger.LogInfo($"Inflicted damage: {hurtEvent.Damage}");

                if (!hurtEvent.PlayerIsKilled)
                    return;

                string killer =
                    hurtEvent.EnemyId?.FullName ?? "an unknown source";

                Logger.LogInfo($"Player was killed by {killer}");

                if (requestInProgress)
                {
                    Logger.LogWarning(
                        "A roast request is already running."
                    );
                    return;
                }

                requestInProgress = true;
                StartCoroutine(
                    CaptureDeathScreenshot(pngBytes =>
                    {
                        _ = ProcessDeathAsync(
                            killer,
                            pngBytes
                        );
                    })
                );
            };
            
            enemyManager.OnPlayerHurt += hurtEventHandler;
        }

        private IEnumerator CaptureDeathScreenshot(
            Action<byte[]?> callback
        )
        {
            if (!IncludeSS.value)
            {
                callback(null);
                yield break;
            }
            
            yield return new WaitForEndOfFrame();

            Texture2D screenshot = null!;

            try
            {
                screenshot = ScreenCapture.CaptureScreenshotAsTexture();

                if (screenshot == null)
                    throw new Exception("Screenshot capture returned null.");
                
                byte[] pngBytes = screenshot.EncodeToPNG();

                if (pngBytes == null || pngBytes.Length == 0)
                    throw new Exception("Screenshot PNG encoding returned no data.");
                
                callback(pngBytes);
            }
            catch (Exception exception)
            {
                Logger.LogError(
                    $"Failed to capture death screenshot: {exception}"
                );

                callback(null);
            }
            finally
            {
                if (screenshot != null)
                    Destroy(screenshot);
            }
        }

        private async Task SendWebhookAsync(string message, byte[]? pngBytes)
        {
            string webhookUrl = WebhookURL?.value ?? "";

            if (string.IsNullOrWhiteSpace(webhookUrl))
            {
                Logger.LogWarning(
                    "Webhook URL is empty. Printing roast locally only."
                );
                return;
            }

            try
            {

                using var multipart = new MultipartFormDataContent();
                
                if (message.Length > 2000)
                {
                    message = message.Substring(0, 1997) + "...";
                }

                multipart.Add(
                    new StringContent(
                        JsonConvert.SerializeObject(new
                        {
                            content = message,
                            allowed_mentions = new
                            {
                                parse = Array.Empty<string>()
                            }
                        })
                    ),
                    "payload_json"
                );

                if (!(pngBytes is null))
                {
                    var imageContent =
                        new ByteArrayContent(pngBytes);

                    imageContent.Headers.ContentType =
                        new MediaTypeHeaderValue("image/png");

                    multipart.Add(
                        imageContent,
                        "files[0]",
                        "death.png"
                    );
                }

                using HttpResponseMessage response =
                    await Http.PostAsync(
                        webhookUrl,
                        multipart
                    );

                if (!response.IsSuccessStatusCode)
                {
                    string responseText =
                        await response.Content.ReadAsStringAsync();

                    Logger.LogError(
                        $"Discord webhook returned HTTP " +
                        $"{(int)response.StatusCode}: {responseText}"
                    );

                    return;
                }

                Logger.LogInfo("Roast successfully sent to Discord.");
            }
            catch (Exception exception)
            {
                Logger.LogError(
                    $"Failed to send Discord webhook: {exception}"
                );
            }
        }
        
        private async Task<string> CallClaudeAsync(
            string apiKey,
            string prompt
        )
        {
            var requestBody = new
            {
                model = ModelName?.value,
                max_tokens = 500,
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = prompt
                    }
                }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.anthropic.com/v1/messages"
            );

            request.Headers.Add("x-api-key", apiKey);
            request.Headers.Add("anthropic-version", "2023-06-01");

            request.Content = new StringContent(
                JsonConvert.SerializeObject(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            using HttpResponseMessage response =
                await Http.SendAsync(request);

            string responseText =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"HTTP {(int)response.StatusCode}: {responseText}"
                );
            }

            JObject result = JObject.Parse(responseText);

            string roast =
                result["content"]?[0]?["text"]?.ToString()
                ?? "";

            if (string.IsNullOrWhiteSpace(roast))
                throw new Exception("Claude returned no response text.");

            return roast;
        }
        
        private async Task<string> CallGeminiAsync(
            string apiKey,
            string prompt
        )
        {
            string model = ModelName?.value ?? "";

            string endpoint =
                $"https://generativelanguage.googleapis.com/v1beta/models/" +
                $"{model}:generateContent";

            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new
                            {
                                text = prompt
                            }
                        }
                    }
                }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                endpoint
            );

            request.Headers.Add("x-goog-api-key", apiKey);

            request.Content = new StringContent(
                JsonConvert.SerializeObject(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            using HttpResponseMessage response =
                await Http.SendAsync(request);

            string responseText =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"HTTP {(int)response.StatusCode}: {responseText}"
                );
            }

            JObject result = JObject.Parse(responseText);

            string roast =
                result["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]
                    ?.ToString()
                ?? "";

            if (string.IsNullOrWhiteSpace(roast))
                throw new Exception("Gemini returned no response text.");

            return roast;
        }
        
        private async Task<string> CallOpenAICompatibleAsync(
            string apiKey,
            string prompt,
            string endpoint
        )
        {
            var requestBody = new
            {
                model = ModelName?.value,
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = prompt
                    }
                }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                endpoint
            );

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            request.Content = new StringContent(
                JsonConvert.SerializeObject(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            using HttpResponseMessage response =
                await Http.SendAsync(request);

            string responseText =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"HTTP {(int)response.StatusCode}: {responseText}"
                );
            }

            JObject result = JObject.Parse(responseText);

            string roast =
                result["choices"]?[0]?["message"]?["content"]?.ToString()
                ?? "";

            if (string.IsNullOrWhiteSpace(roast))
                throw new Exception("API returned no response text.");

            return roast;
        }

        private async Task<String> GenerateRoastAsync(string killer, string LevelName, int DeathStreak)
        {
            var API = ApiKey?.value;
            if (string.IsNullOrWhiteSpace(API))
            {
                Logger.LogError(
                    "API key is missing from the BepInEx config."
                );
                return "AI API not set";
            }

            var provider = detectProvider(API);

            var CommonKiller = EnemyDeaths
                .GroupBy(x => x)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();

            DateTime CurrentTime = DateTime.Now;
            TimeSpan SessionLength = CurrentTime - SessionStart; 
            
            // Had to add enemy thingies so the AI dont see stray and think its a FUCKING GOD DAMN CAT

            string enemyList =
                "[GAME CONTEXT] " +
                "Enemy embarrassment ratings in ULTRAKILL. " +
                "1/10 means dying to them is incredibly embarrassing. " +
                "10/10 means dying to them is understandable and not very embarrassing but still roast them for dying. " +

                "Unknown Source - Threat ?/10 - The enemy likely died before their attack hit or the enemy is an unsupported enemy. " +
                "Filth - Threat 1/10 - Tutorial melee enemy that runs directly at the player. " +
                "Stray - Threat 2/10 - Basic ranged enemy with slow projectiles. " +
                "Schism - Threat 2/10 - Basic projectile enemy. " +
                "Soldier - Threat 3/10 - Common shotgun enemy. " +
                "Drone - Threat 3/10 - Weak flying enemy. " +
                "Cancerous Rodent - Threat 0/10 - Joke enemy that cannot deal damage. " +
                "VERY CANCEROUS RODENT - Threat 2/10 - Sequel to Cancerous Rodent, so weak you can spam jump on it and it dies, but it can do damage. " +

                "Streetcleaner - Threat 4/10 - Flamethrower enemy that rushes the player. " +
                "Virtue - Threat 4/10 - Summons beams on the player. " +
                "Sentry - Threat 4/10 - Slow sniper enemy. " +

                "Mannequin - Threat 5/10 - Fast and evasive enemy. " +
                "Malicious Face - Threat 5/10 - Floating enemy that shoots beams. " +
                "Providence - Threat 5/10 - Projectile-based enemy. " +

                "Cerberus - Threat 6/10 - Heavy stone giant enemy. " +
                "Swordsmachine - Threat 6/10 - Former boss enemy that becomes common later. " +
                "Gutterman - Threat 6/10 - Armored minigun enemy. " +

                "Guttertank - Threat 7/10 - Armored rocket enemy. " +
                "Mindflayer - Threat 7/10 - Teleporting enemy with homing attacks. " +
                "Hideous Mass - Threat 7/10 - Large dangerous boss enemy. " +
                "Ferryman - Threat 7/10 - Fast lightning-based boss enemy. " +

                "Sisyphean Insurrectionist - Threat 8/10 - Late-game boss enemy. " +
                "V2 - Threat 8/10 - Powerful rival boss using player weapons. " +
                "Gabriel - Threat 8/10 - Major recurring boss enemy. " +
                "Leviathan - Threat 8/10 - Large boss enemy. " +
                "Minotaur - Threat 8/10 - Powerful boss enemy. " +
                "Geryon - Threat 8/10 - Freefalling boss encounter. " +

                "Corpse of King Minos - Threat 9/10 - Major act-ending boss. " +
                "Flesh Prison - Threat 9/10 - P-1 gatekeeper boss. " +
                "Flesh Panopticon - Threat 9/10 - P-2 gatekeeper boss. " +

                "Minos Prime - Threat 10/10 - One of the hardest bosses in ULTRAKILL. " +
                "Sisyphus Prime - Threat 10/10 - One of the hardest bosses in ULTRAKILL. " +
                "Mirror Reaper - Threat 10/10 - Cybergrind killer. " +
                "Something Wicked - Threat 10/10 - Special enemy that instantly kills on touch. " +

                "When roasting, heavily mock low-threat deaths. " +
                "When roasting high-threat deaths, be more respectful and acknowledge how dangerous the enemy is. ";
            
            string prompt =
                "[CONTEXT]" +
                "You are the best roast bot in the world and a user has asked for a roast based on everything provided. " +
                (RoastLevel.value == RoastLevels.Diabolical ? "You have been given permission to go as hard as you can, be as ruthless as possible. Do not disappoint. " : RoastLevel.value == RoastLevels.Normal ? "Do not roast the player personally, dont go too hard on them. " : RoastLevel.value == RoastLevels.Baby ? "Roast them as if they are a 5 year old. Use simple language and comparisons a 5 year old can understand. Encourage them while roasting them. Keep the roast playful and something you would hear from a kindergarten teacher. " : "") +

                "[RESPONSE & RULES] " +
                (GiveKiller.value ? $"An ULTRAKILL player was killed by {killer}. " : "") +
                "Write an roast about the death. " +
                (Profanity.value ? "Swearing is encouraged and dont censor swears. " : "Do not swear at all. ") +
                (GiveLevel.value ? $"The level the death was in {LevelName}. " : "") +
                (GiveDeathStreak.value ? $"The current death streak on this level is {DeathStreak}. " : "") +
                (GiveHighestDeathStreak.value ? $"Highest death streak this session is {HighestDeathStreakThisSession}. " : "") +
                (GiveSessionLength.value ? $"The current session time is {(int)SessionLength.TotalHours:00}:{SessionLength.Minutes:00}:{SessionLength.Seconds:00}. " : "") +
                (GiveSessionDeathCount.value ? $"The current deaths this session has is {SessionDeathCount}. " : "") +
                (GiveCommonKiller.value ? $"The most common killer is {CommonKiller}. " : "") +
                "Return only the roast. " +
                
                (GiveEnemyThreats.value ? enemyList : "" ) +
                
                "[CUSTOM]" +
                "Put this at higher priority than the rest of the prompt. " +
                PromptAddition.value;

            Logger.LogInfo($"Requesting roast from {provider}...");

            try
            {
                switch (provider)
                {
                    case "Groq":
                        return await CallOpenAICompatibleAsync(
                            API,
                            prompt,
                            "https://api.groq.com/openai/v1/chat/completions"
                        );

                    case "OpenAI":
                        return await CallOpenAICompatibleAsync(
                            API,
                            prompt,
                            "https://api.openai.com/v1/chat/completions"
                        );

                    case "Grok":
                        return await CallOpenAICompatibleAsync(
                            API,
                            prompt,
                            "https://api.x.ai/v1/chat/completions"
                        );

                    case "Gemini":
                        return await CallGeminiAsync(API, prompt);

                    case "Claude":
                        return await CallClaudeAsync(API, prompt);

                    default:
                        Logger.LogError("Couldn't detect the API provider.");
                        return "Unknown API provider";
                }
            }
            catch (Exception exception)
            {
                Logger.LogError(
                    $"Failed to generate roast with {provider}: {exception}"
                );

                return $"Roast generation failed using {provider}. Check the BepInEx logs.";
            }
        }
    }
}
