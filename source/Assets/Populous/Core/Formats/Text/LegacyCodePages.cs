namespace Populous.Formats.Text
{
    /// <summary>
    /// The original's language files keep Polish (<c>lang07</c>) and Russian (<c>lang08</c>) as 8-bit Windows code-page bytes
    /// widened to UTF-16 (U+0080 … U+00FF stand for bytes 0x80 … 0xFF of code page 1250 / 1251): this maps them back to the
    /// real characters. Tables written out, so no code-page provider is needed.
    /// </summary>
    public static class LegacyCodePages
    {
        /// <summary>Code page of Central European (Polish).</summary>
        public const int CentralEuropean = 1250;

        /// <summary>Code page of Cyrillic (Russian).</summary>
        public const int Cyrillic = 1251;

        private const string Cp1250 = "\u20ac\ufffd\u201a\ufffd\u201e\u2026\u2020\u2021\ufffd\u2030\u0160\u2039\u015a\u0164\u017d\u0179\ufffd\u2018\u2019\u201c\u201d\u2022\u2013\u2014\ufffd\u2122\u0161\u203a\u015b\u0165\u017e\u017a\u00a0\u02c7\u02d8\u0141\u00a4\u0104\u00a6\u00a7\u00a8\u00a9\u015e\u00ab\u00ac\u00ad\u00ae\u017b\u00b0\u00b1\u02db\u0142\u00b4\u00b5\u00b6\u00b7\u00b8\u0105\u015f\u00bb\u013d\u02dd\u013e\u017c\u0154\u00c1\u00c2\u0102\u00c4\u0139\u0106\u00c7\u010c\u00c9\u0118\u00cb\u011a\u00cd\u00ce\u010e\u0110\u0143\u0147\u00d3\u00d4\u0150\u00d6\u00d7\u0158\u016e\u00da\u0170\u00dc\u00dd\u0162\u00df\u0155\u00e1\u00e2\u0103\u00e4\u013a\u0107\u00e7\u010d\u00e9\u0119\u00eb\u011b\u00ed\u00ee\u010f\u0111\u0144\u0148\u00f3\u00f4\u0151\u00f6\u00f7\u0159\u016f\u00fa\u0171\u00fc\u00fd\u0163\u02d9";

        private const string Cp1251 = "\u0402\u0403\u201a\u0453\u201e\u2026\u2020\u2021\u20ac\u2030\u0409\u2039\u040a\u040c\u040b\u040f\u0452\u2018\u2019\u201c\u201d\u2022\u2013\u2014\ufffd\u2122\u0459\u203a\u045a\u045c\u045b\u045f\u00a0\u040e\u045e\u0408\u00a4\u0490\u00a6\u00a7\u0401\u00a9\u0404\u00ab\u00ac\u00ad\u00ae\u0407\u00b0\u00b1\u0406\u0456\u0491\u00b5\u00b6\u00b7\u0451\u2116\u0454\u00bb\u0458\u0405\u0455\u0457\u0410\u0411\u0412\u0413\u0414\u0415\u0416\u0417\u0418\u0419\u041a\u041b\u041c\u041d\u041e\u041f\u0420\u0421\u0422\u0423\u0424\u0425\u0426\u0427\u0428\u0429\u042a\u042b\u042c\u042d\u042e\u042f\u0430\u0431\u0432\u0433\u0434\u0435\u0436\u0437\u0438\u0439\u043a\u043b\u043c\u043d\u043e\u043f\u0440\u0441\u0442\u0443\u0444\u0445\u0446\u0447\u0448\u0449\u044a\u044b\u044c\u044d\u044e\u044f";

        /// <summary>The code page of the language file <paramref name="index"/> (langNN), or 0 when it is real UTF-16.</summary>
        public static int OfLanguageFile(int index) => index == 7 ? CentralEuropean : index == 8 ? Cyrillic : 0;

        /// <summary><paramref name="text"/> with its widened bytes mapped through <paramref name="codePage"/> (0 = unchanged).</summary>
        public static string Fix(string text, int codePage)
        {
            if (codePage == 0 || string.IsNullOrEmpty(text))
            {
                return text;
            }

            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                chars[i] = Map(chars[i], codePage);
            }

            return new string(chars);
        }

        /// <summary>The character byte <paramref name="c"/> stands for in <paramref name="codePage"/> (0 or below 0x80 = unchanged; U+FFFD when the code page leaves it undefined).</summary>
        public static char Map(char c, int codePage)
        {
            string table = codePage == CentralEuropean ? Cp1250 : codePage == Cyrillic ? Cp1251 : null;
            return table != null && c >= 0x80 && c <= 0xff ? table[c - 0x80] : c;
        }
    }
}
