#if NET6_0_OR_GREATER && WINDOWS
using System;
using System.Reflection;

namespace Kiln.Runtime;

/// <summary>
/// Turns the runtime's internal method handle - the address a debugger reports for a method - back
/// into reflection's view of that method. There is no public way to do this; the runtime does it for
/// itself through two internal members, which are borrowed here.
/// </summary>
internal static class MethodHandles
{
    private const BindingFlags Hidden =
        BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DoNotWrapExceptions;

    private static ConstructorInfo _wrapHandle;
    private static MethodInfo _resolve;

    /// <summary>The method behind <paramref name="handle"/>, or null when the runtime does not know it.</summary>
    internal static MethodBase Resolve(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return null;

        if (_resolve == null)
        {
            var coreLibrary = typeof(RuntimeMethodHandle).Assembly;
            var handleType = Lookup.Type(coreLibrary, "System.RuntimeMethodHandleInternal");
            var runtimeType = Lookup.Type(coreLibrary, "System.RuntimeType");

            _wrapHandle = handleType.GetConstructor(Hidden, null, new[] { typeof(IntPtr) }, null)
                ?? throw new MissingMemberException("RuntimeMethodHandleInternal cannot be made from a pointer.");
            _resolve = runtimeType.GetMethod("GetMethodBase", Hidden, null, new[] { runtimeType, handleType }, null)
                ?? throw new MissingMemberException("RuntimeType has no GetMethodBase.");
        }

        var wrapped = _wrapHandle.Invoke(new object[] { handle });
        return (MethodBase)_resolve.Invoke(null, new[] { null, wrapped });
    }
}
#endif
