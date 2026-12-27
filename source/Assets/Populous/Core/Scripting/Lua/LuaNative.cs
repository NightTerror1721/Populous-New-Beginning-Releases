#nullable enable

using System;
using System.Runtime.InteropServices;
using System.Security;

namespace Populous.Scripting.Lua
{
    /// <summary>
    /// Raw Lua 5.5 C API, loaded as <c>lua55</c> (<c>lua55.dll</c>, <c>liblua55.so</c>). Only the functions the game
    /// uses; add more as they are needed. C macros of the API (<c>lua_pcall</c>, <c>lua_tonumber</c>,
    /// <c>luaL_loadbuffer</c>…) are written here as C# helpers over the real exports. Strings are UTF-8 and
    /// null-terminated unless a length is passed. Not thread-safe: one <c>lua_State</c> per thread.
    /// </summary>
    [SuppressUnmanagedCodeSecurity]
    public static unsafe class LuaNative
    {
        public const string Library = "lua55";

        /// <summary><c>LUA_VERSION_NUM</c> of the headers these bindings follow.</summary>
        public const int LUA_VERSION_NUM = 505;

        /// <summary><c>-(INT_MAX/2 + 1000)</c> in Lua 5.5.</summary>
        public const int LUA_REGISTRYINDEX = -(int.MaxValue / 2 + 1000);
        public const int LUA_RIDX_GLOBALS = 2;
        public const int LUA_MULTRET = -1;

        public const int LUA_OK = 0;
        public const int LUA_YIELD = 1;
        public const int LUA_ERRRUN = 2;
        public const int LUA_ERRSYNTAX = 3;
        public const int LUA_ERRMEM = 4;
        public const int LUA_ERRERR = 5;

        public const int LUA_TNONE = -1;
        public const int LUA_TNIL = 0;
        public const int LUA_TBOOLEAN = 1;
        public const int LUA_TLIGHTUSERDATA = 2;
        public const int LUA_TNUMBER = 3;
        public const int LUA_TSTRING = 4;
        public const int LUA_TTABLE = 5;
        public const int LUA_TFUNCTION = 6;
        public const int LUA_TUSERDATA = 7;
        public const int LUA_TTHREAD = 8;

        public const int LUA_GCSTOP = 0;
        public const int LUA_GCRESTART = 1;
        public const int LUA_GCCOLLECT = 2;
        public const int LUA_GCCOUNT = 3;
        public const int LUA_GCCOUNTB = 4;
        public const int LUA_GCSTEP = 5;
        public const int LUA_GCISRUNNING = 6;
        public const int LUA_GCGEN = 7;
        public const int LUA_GCINC = 8;

        // State
        /// <summary>Uses Lua's default allocator, panic and warning handlers, and the fixed build-time hash seed.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr luaL_newstate();

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_close(IntPtr L);

        /// <summary>The hash seed new states get: fixed at build time (see <c>Tools/Lua/build.sh</c>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern uint luaL_makeseed(IntPtr L);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void luaL_openselectedlibs(IntPtr L, int load, int preload);

        public static void luaL_openlibs(IntPtr L) => luaL_openselectedlibs(L, ~0, 0);

        /// <summary>
        /// C signature is variadic (<c>int lua_gc(lua_State*, int what, ...)</c>). Declared with one pointer-sized
        /// argument: LUA_GCSTEP reads it as <c>size_t</c> (step size in bytes); STOP, RESTART, COLLECT, COUNT and
        /// COUNTB ignore it. Options with other arguments (GEN, INC, PARAM) need their own overload.
        /// </summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_gc(IntPtr L, int what, nuint data);

        // Loading and calling
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int luaL_loadbufferx(IntPtr L, byte* buff, nuint size, byte* name, byte* mode);

        /// <summary>Loads text only (<c>mode = "t"</c>): precompiled bytecode is refused, it can break the VM.</summary>
        public static int luaL_loadbuffer(IntPtr L, byte* buff, nuint size, byte* name)
        {
            byte* textMode = stackalloc byte[2] { (byte)'t', 0 };
            return luaL_loadbufferx(L, buff, size, name, textMode);
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_pcallk(IntPtr L, int nargs, int nresults, int errfunc, nint ctx, IntPtr k);

        public static int lua_pcall(IntPtr L, int nargs, int nresults, int errfunc) =>
            lua_pcallk(L, nargs, nresults, errfunc, 0, IntPtr.Zero);

        // Stack
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_gettop(IntPtr L);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_settop(IntPtr L, int idx);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_type(IntPtr L, int idx);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_isinteger(IntPtr L, int idx);

        // Reading values
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern double lua_tonumberx(IntPtr L, int idx, int* isnum);

        public static double lua_tonumber(IntPtr L, int idx) => lua_tonumberx(L, idx, null);

        /// <summary>Lua 5.5 integers are 64-bit (<c>lua_Integer = long long</c>).</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern long lua_tointegerx(IntPtr L, int idx, int* isnum);

        public static long lua_tointeger(IntPtr L, int idx) => lua_tointegerx(L, idx, null);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_toboolean(IntPtr L, int idx);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern byte* lua_tolstring(IntPtr L, int idx, nuint* len);

        // Pushing values
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_pushnil(IntPtr L);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_pushnumber(IntPtr L, double n);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_pushinteger(IntPtr L, long n);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_pushboolean(IntPtr L, int b);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern byte* lua_pushlstring(IntPtr L, byte* s, nuint len);

        /// <summary>Pushes a C function: a pointer from <c>Marshal.GetFunctionPointerForDelegate</c> of a <see cref="LuaCFunction"/>.</summary>
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_pushcclosure(IntPtr L, IntPtr fn, int n);

        // Tables and globals
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_getfield(IntPtr L, int idx, byte* k);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_setfield(IntPtr L, int idx, byte* k);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_getglobal(IntPtr L, byte* name);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern void lua_setglobal(IntPtr L, byte* name);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        public static extern int lua_rawgeti(IntPtr L, int idx, long n);

        public static void lua_pop(IntPtr L, int n) => lua_settop(L, -n - 1);
    }
}
