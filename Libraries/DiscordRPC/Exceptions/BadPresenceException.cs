using System;

namespace Vorx.Libraries.DiscordRPC.Exceptions
{
    public class BadPresenceException : Exception
    {
        internal BadPresenceException(string message) : base(message) { }
    }
}
