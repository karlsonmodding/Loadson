using System.Reflection;
#if !LoadsonAPI
using System.Runtime.CompilerServices;
#endif
using System.Runtime.InteropServices;

#if !LoadsonAPI
[assembly: InternalsVisibleTo("Launcher")]
#endif
[assembly: AssemblyTitle("Loadson.Net")]
[assembly: AssemblyProduct("Loadson")]
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
