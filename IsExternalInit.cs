// Compiler shim required to use C# 9 `init`-only properties (and therefore
// positional `record` types, which generate them) on .NET Framework.
//
// The compiler emits references to System.Runtime.CompilerServices.IsExternalInit
// whenever an `init` accessor is used. .NET Core / .NET 5+ ship this type in the
// BCL, but .NET Framework 4.7.2 does not — so we provide it ourselves. It carries
// no behavior; its mere existence lets `init` (and `record`) compile.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
