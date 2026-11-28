using System.Runtime.CompilerServices;

// Casino.Core holds dealing, wager legality, settlement and floor scheduling.
// It must not reference UnityEngine (enforced by noEngineReferences in Casino.Core.asmdef)
// so the same rules can run in tests, on a server, or behind a future online client.
[assembly: InternalsVisibleTo("Assembly-CSharp")]
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
[assembly: InternalsVisibleTo("Casino.Core.Tests")]
