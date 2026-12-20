using System.Reflection;

namespace Loadson
{
    public static class Console
    {
        /// <summary>
        /// Log a string to the console (and file)
        /// </summary>
        /// <param name="str">The string to be logged</param>
        public static void Log(string str)
        {
#if !LoadsonAPI
            LoadsonInternal.Console.Log("[" + Assembly.GetCallingAssembly().GetName().Name + "] " + str);
#endif
        }

        public static void OpenConsole()
        {
#if !LoadsonAPI
            LoadsonInternal.Console.OpenConsole();
#endif
        }
    }
}
