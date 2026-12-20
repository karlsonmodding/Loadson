namespace LoadsonAPI
{
    public static class DiscordAPI
    {
        /// <summary>
        /// Get the Discord instance created by Loadson
        /// </summary>
        public static Discord.Discord Discord
        {
#if !LoadsonAPI
            get => LoadsonInternal.Loader.discord;
#else
            get => null;
#endif
        }
        /// <summary>
        /// Get the local Discord user
        /// </summary>
        public static Discord.User User
        {
#if !LoadsonAPI
            get => LoadsonInternal.Loader.discord_user;
#else
            get => new Discord.User();
#endif
        }
        /// <summary>
        /// Get the Bearer token for username and profile picture.
        /// You can use this in your server-side API to validate user.
        /// </summary>
        public static string Bearer
        {
#if !LoadsonAPI
            get => LoadsonInternal.Loader.discord_token;
#else
            get => "";
#endif
        }
        /// <summary>
        /// True if discord initialized without errors.
        /// </summary>
        public static bool HasDiscord
        {
#if !LoadsonAPI
            get => LoadsonInternal.Loader.discord_exists;
#else
            get => false;
#endif
        }

        /// <summary>
        /// Change Discord RPC. Only non-default values will be changed.
        /// </summary>
        /// <param name="largeImage">Key of the large image</param>
        /// <param name="largeText">Text for hovering large image</param>
        /// <param name="smallImage">Key of the small image</param>
        /// <param name="smallText">Text for hovering small image</param>
        /// <param name="details">Text to show on detail</param>
        /// <param name="state">Text to show on state</param>
        /// <param name="party">Party info</param>
        /// <param name="secrets">Party join/spectate secrets</param>
        public static void UpdateRPC(string largeImage = "", string largeText = "", string smallImage = "", string smallText = "", string details = "", string state = "", Discord.ActivityParty? party = null, Discord.ActivitySecrets? secrets = null)
        {
#if !LoadsonAPI
            LoadsonInternal.DiscordRPC.UpdateRPC(largeImage, largeText, smallImage, smallText, details, state, party, secrets);
#endif
        }
    }
}
