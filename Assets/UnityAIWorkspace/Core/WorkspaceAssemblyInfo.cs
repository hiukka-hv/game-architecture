using System.Runtime.CompilerServices;

// The default Unity Editor assembly is the only consumer of the private
// transaction journal boundary. Keep mutation coordination non-public.
// This Core file has no UnityEngine/UnityEditor dependency.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
