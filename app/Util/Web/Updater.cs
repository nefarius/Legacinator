using System;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;

using Nefarius.Utilities.Assembly;

using Newtonsoft.Json;

using Serilog;

namespace Legacinator.Util.Web;

internal static class Updater
{
    private const string LatestReleaseUrl =
        "https://aiu.api.nefarius.systems/api/github/nefarius/Legacinator/updates?asJson=true&allowAny=true";

    public static async Task<bool> IsUpdateAvailableAsync()
    {
        try
        {
            Version current = Assembly.GetEntryAssembly()!.GetFileVersion();
            using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(5) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"Legacinator/{current}");
            string response = await client.GetStringAsync(LatestReleaseUrl).ConfigureAwait(false);
            Release latest = JsonConvert.DeserializeObject<Release>(response);
            return latest is { Draft: false, Prerelease: false } &&
                Legacinator.Core.ReleaseRules.IsNewer(latest.TagName, current);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Update check failed, continuing with local detection");
            return false;
        }
    }

    private sealed class Release
    {
        [JsonProperty("tag_name")]
        public string TagName { get; set; }

        [JsonProperty("draft")]
        public bool Draft { get; set; }

        [JsonProperty("prerelease")]
        public bool Prerelease { get; set; }
    }
}
