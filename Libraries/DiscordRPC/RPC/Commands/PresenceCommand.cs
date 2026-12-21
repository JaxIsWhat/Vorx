using Vorx.Libraries.DiscordRPC.Entities;
using Vorx.Libraries.DiscordRPC.RPC.Payload;
using Valve.Newtonsoft.Json;

namespace Vorx.Libraries.DiscordRPC.RPC.Commands
{
    internal class PresenceCommand : ICommand
    {
        [JsonProperty("pid")]
        public int PID { get; set; }

        [JsonProperty("activity")]
        public RichPresence Presence { get; set; }

        public IPayload PreparePayload(long nonce)
        {
            return new ArgumentPayload(this, nonce)
            {
                Command = Command.SetActivity
            };
        }
    }
}
