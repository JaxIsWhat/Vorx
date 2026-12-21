using Valve.Newtonsoft.Json;

namespace Vorx.Libraries.DiscordRPC.IO
{
    internal class Handshake
    {
        [JsonProperty("v")]
        public int Version { get; set; }

        [JsonProperty("client_id")]
        public string ClientID { get; set; }
    }
}
