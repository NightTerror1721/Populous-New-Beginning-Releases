using System;
using QFSW.QC;

namespace Populous.DevConsole.Saving
{
    /// <summary>
    /// Console commands to save and load the match on screen (plan F17.3 S.6, A6) before the Save and Load screens exist:
    /// <c>save.write</c>, <c>save.quick</c>, <c>save.list</c>, <c>save.load</c> and <c>save.verify</c>. The app does the
    /// work; each command returns its one-line result.
    /// </summary>
    public sealed class SaveConsoleCommands
    {
        private readonly Func<string, string> _write;
        private readonly Func<string> _quick;
        private readonly Func<string> _list;
        private readonly Func<string, string> _load;
        private readonly Func<string> _verify;

        /// <summary>Commands calling the app's save actions.</summary>
        public SaveConsoleCommands(Func<string, string> write, Func<string> quick, Func<string> list, Func<string, string> load, Func<string> verify)
        {
            _write = write ?? throw new ArgumentNullException(nameof(write));
            _quick = quick ?? throw new ArgumentNullException(nameof(quick));
            _list = list ?? throw new ArgumentNullException(nameof(list));
            _load = load ?? throw new ArgumentNullException(nameof(load));
            _verify = verify ?? throw new ArgumentNullException(nameof(verify));
        }

        /// <summary>Saves the match as <paramref name="name"/>.</summary>
        [Command("save.write", "Saves the match on screen under a name (overwrites a save of that name)", MonoTargetType.Registry)]
        public string Write(string name) => _write(name);

        /// <summary>Quick save in the next of the 3 rotating slots.</summary>
        [Command("save.quick", "Quick save (3 rotating slots)", MonoTargetType.Registry)]
        public string Quick() => _quick();

        /// <summary>The saves of this mode, newest first.</summary>
        [Command("save.list", "Lists the saves of this mode, newest first", MonoTargetType.Registry)]
        public string List() => _list();

        /// <summary>Loads the save named <paramref name="name"/> (next frame).</summary>
        [Command("save.load", "Loads a save of this mode by name (next frame)", MonoTargetType.Registry)]
        public string Load(string name) => _load(name);

        /// <summary>Saves in memory, loads into a new match and compares (A6).</summary>
        [Command("save.verify", "Saves in memory, loads it into a second match and checks the copy hashes and saves the same", MonoTargetType.Registry)]
        public string Verify() => _verify();
    }
}
