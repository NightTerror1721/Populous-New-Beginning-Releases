#nullable enable

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using static Populous.Scripting.Lua.LuaNative;

namespace Populous.Scripting.Lua
{
    /// <summary>
    /// One Lua 5.5 state. Thin and allocation-free on the hot path: values are read from the stack directly.
    /// Not thread-safe. Dispose closes the state.
    /// </summary>
    public sealed unsafe class LuaState : IDisposable
    {
        private IntPtr _handle;
        private readonly List<LuaCFunction> _callbacks = new List<LuaCFunction>();   // kept alive while Lua can call them

        public LuaState(bool openStandardLibraries = true)
        {
            _handle = luaL_newstate();
            if (_handle == IntPtr.Zero)
                throw new OutOfMemoryException("Lua could not create a state.");
            if (openStandardLibraries)
                luaL_openlibs(_handle);
        }

        /// <summary>The raw <c>lua_State*</c>, for <see cref="LuaNative"/> calls.</summary>
        public IntPtr Handle => _handle != IntPtr.Zero ? _handle : throw new ObjectDisposedException(nameof(LuaState));

        public int Top => lua_gettop(Handle);

        /// <summary>Memory used by this state, in bytes.</summary>
        public long MemoryBytes => lua_gc(Handle, LUA_GCCOUNT, 0) * 1024L + lua_gc(Handle, LUA_GCCOUNTB, 0);

        /// <summary>
        /// Loads and runs a chunk, leaving its results on the stack (all of them for <see cref="LUA_MULTRET"/>).
        /// Returns how many values it left.
        /// </summary>
        /// <exception cref="LuaException">Syntax or runtime error; the stack is left as it was.</exception>
        public int Execute(string code, string chunkName = "=chunk", int results = LUA_MULTRET)
        {
            IntPtr L = Handle;
            int baseTop = lua_gettop(L);
            int status = Load(L, code, chunkName);
            if (status == LUA_OK)
                status = lua_pcall(L, 0, results, 0);
            if (status != LUA_OK)
            {
                string message = ToStringValue(-1) ?? "unknown Lua error";
                lua_settop(L, baseTop);
                throw new LuaException(status, message);
            }
            return lua_gettop(L) - baseTop;
        }

        public void Pop(int count) => lua_pop(Handle, count);

        public int TypeAt(int index) => lua_type(Handle, index);

        public double ToNumber(int index) => lua_tonumber(Handle, index);

        /// <summary>True when the value is a number with the integer subtype (Lua 5.5: <c>math.type(v) == "integer"</c>).</summary>
        public bool IsInteger(int index) => lua_isinteger(Handle, index) != 0;

        /// <summary>The 64-bit integer at <paramref name="index"/> (a float with an exact integer value and a numeric string such as "10" convert; anything else is 0).</summary>
        public long ToInteger(int index) => lua_tointeger(Handle, index);

        public bool ToBoolean(int index) => lua_toboolean(Handle, index) != 0;

        /// <summary>The string (or number, converted) at <paramref name="index"/>, or null. Allocates the string.</summary>
        public string? ToStringValue(int index)
        {
            nuint length;
            byte* text = lua_tolstring(Handle, index, &length);
            return text == null ? null : Encoding.UTF8.GetString(text, checked((int)length));
        }

        /// <summary>Sets a global to a C# callback (see <see cref="LuaCFunction"/> for its rules).</summary>
        public void SetGlobalFunction(string name, LuaCFunction function)
        {
            IntPtr L = Handle;
            _callbacks.Add(function);
            lua_pushcclosure(L, Marshal.GetFunctionPointerForDelegate(function), 0);
            SetGlobal(L, name);
        }

        public void SetGlobalNumber(string name, double value)
        {
            IntPtr L = Handle;
            lua_pushnumber(L, value);
            SetGlobal(L, name);
        }

        public void SetGlobalInteger(string name, long value)
        {
            IntPtr L = Handle;
            lua_pushinteger(L, value);
            SetGlobal(L, name);
        }

        public void Dispose()
        {
            if (_handle == IntPtr.Zero)
                return;
            lua_close(_handle);
            _handle = IntPtr.Zero;
            _callbacks.Clear();
        }

        private static int Load(IntPtr L, string code, string chunkName)
        {
            int codeBytes = Encoding.UTF8.GetByteCount(code);
            byte[] codeBuffer = ArrayPool<byte>.Shared.Rent(Math.Max(codeBytes, 1));
            try
            {
                Encoding.UTF8.GetBytes(code, 0, code.Length, codeBuffer, 0);
                fixed (byte* codePtr = codeBuffer)
                {
                    byte* namePtr = stackalloc byte[Encoding.UTF8.GetMaxByteCount(chunkName.Length) + 1];
                    fixed (char* nameChars = chunkName)
                        namePtr[Encoding.UTF8.GetBytes(nameChars, chunkName.Length, namePtr, int.MaxValue)] = 0;
                    return luaL_loadbuffer(L, codePtr, (nuint)codeBytes, namePtr);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(codeBuffer);
            }
        }

        /// <summary>Pops the value on top of the stack into the global <paramref name="name"/>.</summary>
        private static void SetGlobal(IntPtr L, string name)
        {
            byte* namePtr = stackalloc byte[Encoding.UTF8.GetMaxByteCount(name.Length) + 1];
            fixed (char* nameChars = name)
                namePtr[Encoding.UTF8.GetBytes(nameChars, name.Length, namePtr, int.MaxValue)] = 0;
            lua_setglobal(L, namePtr);
        }
    }
}
