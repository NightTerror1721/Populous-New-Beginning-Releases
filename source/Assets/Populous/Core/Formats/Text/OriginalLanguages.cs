namespace Populous.Formats.Text
{
    /// <summary>The languages of the original's <c>language/langNN.dat</c>: NN is the index into <see cref="Codes"/>.</summary>
    public static class OriginalLanguages
    {
        /// <summary>ISO codes by file index: lang00 English … lang10 Japanese (checked against the files' string 753).</summary>
        public static readonly string[] Codes = { "en", "fr", "de", "it", "es", "sv", "nl", "pl", "ru", "pt", "ja" };

        /// <summary>The file name of language <paramref name="index"/>.</summary>
        public static string FileName(int index) => "lang" + index.ToString("00") + ".dat";
    }
}
