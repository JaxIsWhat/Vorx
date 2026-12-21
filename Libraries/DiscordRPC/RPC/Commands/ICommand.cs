using Vorx.Libraries.DiscordRPC.RPC.Payload;

namespace Vorx.Libraries.DiscordRPC.RPC.Commands
{
    internal interface ICommand
    {
        IPayload PreparePayload(long nonce);
    }
}
