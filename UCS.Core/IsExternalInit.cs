// net48 has no IsExternalInit, which every `record` / `init` accessor emitted
// by C# 9+ expects. This shim is the standard Framework-side stand-in.
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit
{
}
