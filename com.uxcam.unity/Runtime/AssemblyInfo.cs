using System.Runtime.CompilerServices;
using UnityEngine.Scripting;

// With auto-start, nothing may reference this assembly, and packages can't ship link.xml.
[assembly: AlwaysLinkAssembly]

[assembly: InternalsVisibleTo("UXCam.Unity.Editor")]
[assembly: InternalsVisibleTo("UXCam.Unity.Tests.Editor")]
