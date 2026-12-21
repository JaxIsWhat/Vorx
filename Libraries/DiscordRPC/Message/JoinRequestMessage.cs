using Vorx.Libraries.DiscordRPC.Entities;
using Valve.Newtonsoft.Json;

namespace Vorx.Libraries.DiscordRPC.Message
{
    public class JoinRequestMessage : IMessage
    {
        public override MessageType Type { get { return MessageType.JoinRequest; } }

        [JsonProperty("user")]
        public User User { get; internal set; }
    }
}
