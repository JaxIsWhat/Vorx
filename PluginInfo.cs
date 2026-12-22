/*
 * Vorx  PluginInfo.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Vorx
 * https://github.com/JaxIsWhat/Vorx
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

namespace Vorx
{
    public class PluginInfo
    {
        public const string GUID = "org.vorx.gorillatag.vorx";
        public const string Name = "Vorx";
        public const string Description = "Created by @JaxIsWhat with love <3";
        public const string BuildTimestamp = "2026-12-22T05:34:21Z";

        public const string Version = "2.0.1.2";
        public const string Platform = "PC";

        public const string BaseDirectory =
#if LEGAL || LEGAL_DEBUG
            "Vorx/Legal";
#else
            "Vorx";
#endif

        // Mirror base URLs for the API and websocket, in failover order. Some ISPs block
        // the primary because of an old false-positive malware report, so the menu falls
        // back through this list when a mirror cannot be reached.
        private static string[] serverMirrors =
        {
            "https://iidk.online",
            "https://iidk.space",
            "https://iidk.gay"
        };

        public static string[] ServerMirrors
        {
            get => serverMirrors;
            set
            {
                if (value == null || value.Length == 0)
                    return;

                serverMirrorIndex = 0;
                serverMirrors = value;
            }
        }

        private static int serverMirrorIndex;

        public static string ServerAPI => ServerMirrors[serverMirrorIndex];

        // Advances to the next mirror, wrapping around. Returns false if there is nothing to rotate to.
        public static bool RotateServerMirror()
        {
            if (ServerMirrors.Length <= 1)
                return false;

            serverMirrorIndex = (serverMirrorIndex + 1) % ServerMirrors.Length;
            return true;
        }

        public const string SigningKey = "<RSAKeyValue><Modulus>vDNofuOMjRJZp1BaI6Cy9QhMYjtpILREM7QuqrYE+b5FlkJXuR0NBGkxPD+DFacGWTRfh8iwDtrFlDF07UyOeWz4KesWTOORqYVpylNIBFaYfXg4nx4Ai3PzB41/mMuS1SmoxoqT0vsKVZ2YxRD1ew79gE+5lAJod+KLJgQuSTACT/H53QvWayKshABMEKsTrw6b/khmoqk+ZlYhKZx8WkLXboNv0HGPb6hAHXIjc23oiaAk0lALZg2/Fd4eclXCidC1Nys4ODVmwPhvlR6jjEyWCuwssaWX580ZrAUN2+FkqtiLDl6YT0Qdk+eF2oFHv8jMGemfAXbZcPqhOEYhNXibn5WgzSUjookONgMcUvUVWutspQS2hFZltXOwRQnuR+FcQHmuDR+lQmaMM7wDXomg+kyh277Gxlmoin7UzSiGk4/a51PV+H2e9UaSHrd4WO4g//cwEZ0ABOkT2JUo9YErzQTd1ugdlhYMNAp+cJr+AV4vFcgfwumXYV2qY9ix</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        public static string GitMaster = "https://github.com/JaxIsWhat/Vorx";
        public static string DonateMaster = "https://github.com/JaxIsWhat/Vorx";
        public static string DiscordInvite = "https://discord.gg/vorx";
        public static string GeneratedFileFooter => $"Text file generated with Vorx || {GitMaster}";

        public const string ClientResourcePath = "Vorx.Resources.Client";
        public static string ServerResourcePath
        {
            get => "https://raw.githubusercontent.com/JaxIsWhat/Vorx/master/Resources/Server";
        }

        public const string Logo = @"╲  ╱  ╔═╗  ╔═╗  ╲ ╱
 ╲╱   ║ ║  ║═╣   ╳
  ║   ╚═╝  ╚═╝  ╱ ╲";

#if DEBUG || LEGAL_DEBUG
        public static bool BetaBuild = true;
#else
        public static bool BetaBuild = false;
#endif
    }
}
