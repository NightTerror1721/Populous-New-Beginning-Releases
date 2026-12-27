#nullable enable

using System;
using System.Runtime.InteropServices;
using System.Security;

namespace Populous.Scripting.Lua
{
    /// <summary>
    /// A C function called from Lua. Implement it as a static method marked
    /// <c>[AOT.MonoPInvokeCallback(typeof(LuaCFunction))]</c> (needed by IL2CPP), keep the delegate alive
    /// while Lua can call it, and never let an exception escape it.
    /// </summary>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int LuaCFunction(IntPtr L);
}
