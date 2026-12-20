namespace LoadsonAPI
{
    public class ImGUI_WID
    {
        /// <summary>
        /// Get next available Unity ImGUI window id
        /// </summary>
        /// <returns>The window id</returns>
        public static int GetWindowId() =>
#if !LoadsonAPI
            current++;
        private static int current = 0;
#else
            0;
#endif
    }
}
