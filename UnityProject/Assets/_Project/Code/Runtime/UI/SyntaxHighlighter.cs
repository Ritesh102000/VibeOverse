using System;
using System.Collections.Generic;
using System.IO;

namespace ObliteratusAI.UI
{
    /// <summary>One colored run of characters within a line.</summary>
    internal readonly struct SyntaxToken
    {
        public readonly int Start;
        public readonly int Length;
        public readonly byte Kind;

        public SyntaxToken(int start, int length, byte kind)
        {
            Start = start;
            Length = length;
            Kind = kind;
        }
    }

    /// <summary>
    /// Line-local tokenizer for the in-game editor. Produces positioned
    /// tokens (normal/keyword/string/comment/number/call) that the editor
    /// draws as separately colored monospace labels — no rich text, so
    /// file content can never be misparsed as markup. Block comments are
    /// approximated line-locally; that trade-off is deliberate.
    /// </summary>
    internal static class SyntaxHighlighter
    {
        public const byte KindNormal = 0;
        public const byte KindKeyword = 1;
        public const byte KindString = 2;
        public const byte KindComment = 3;
        public const byte KindNumber = 4;
        public const byte KindCall = 5;

        internal sealed class Language
        {
            public HashSet<string> Keywords;
            public string LineComment;
            public bool HashComment;
        }

        private static readonly Dictionary<string, Language> ByExtension = Build();

        private static Dictionary<string, Language> Build()
        {
            Language cSharp = new Language
            {
                LineComment = "//",
                Keywords = Words(
                    "public private protected internal static void class struct "
                    + "interface enum namespace using var new return if else for "
                    + "foreach while do switch case break continue null true false "
                    + "this base override virtual sealed readonly const string int "
                    + "float bool double long try catch finally throw async await "
                    + "out ref in is as get set partial where abstract event delegate")
            };
            Language javaScript = new Language
            {
                LineComment = "//",
                Keywords = Words(
                    "const let var function return if else for while do switch case "
                    + "break continue null undefined true false class extends new "
                    + "this import export from default async await try catch finally "
                    + "throw typeof instanceof of in interface type enum yield "
                    + "static get set")
            };
            Language python = new Language
            {
                HashComment = true,
                Keywords = Words(
                    "def class return if elif else for while import from as pass "
                    + "break continue None True False try except finally raise with "
                    + "lambda global nonlocal yield async await in is not and or del "
                    + "print self match case")
            };
            Language go = new Language
            {
                LineComment = "//",
                Keywords = Words(
                    "func package import return if else for range switch case break "
                    + "continue var const type struct interface map chan go defer "
                    + "select nil true false fallthrough goto")
            };
            Language cFamily = new Language
            {
                LineComment = "//",
                HashComment = true,
                Keywords = Words(
                    "int char float double void long short unsigned signed struct "
                    + "union enum typedef static extern const return if else for "
                    + "while do switch case break continue sizeof include define "
                    + "ifdef ifndef endif pragma nullptr true false class public "
                    + "private protected template typename namespace using new delete "
                    + "virtual override auto bool")
            };
            Language shell = new Language
            {
                HashComment = true,
                Keywords = Words(
                    "if then else elif fi for do done while until case esac function "
                    + "echo export local return exit set source in")
            };
            Language rust = new Language
            {
                LineComment = "//",
                Keywords = Words(
                    "fn let mut pub use struct impl enum match if else for while "
                    + "loop return true false mod crate self super trait where async "
                    + "await move ref const static dyn box in")
            };
            Language java = new Language
            {
                LineComment = "//",
                Keywords = Words(
                    "public private protected static void class interface enum "
                    + "extends implements import package return if else for while do "
                    + "switch case break continue null true false this super new try "
                    + "catch finally throw throws final abstract int long float "
                    + "double boolean char String var record")
            };
            Language json = new Language
            {
                Keywords = Words("true false null")
            };

            return new Dictionary<string, Language>(StringComparer.OrdinalIgnoreCase)
            {
                [".cs"] = cSharp,
                [".js"] = javaScript,
                [".mjs"] = javaScript,
                [".ts"] = javaScript,
                [".tsx"] = javaScript,
                [".jsx"] = javaScript,
                [".py"] = python,
                [".go"] = go,
                [".c"] = cFamily,
                [".h"] = cFamily,
                [".cpp"] = cFamily,
                [".hpp"] = cFamily,
                [".cc"] = cFamily,
                [".sh"] = shell,
                [".zsh"] = shell,
                [".rs"] = rust,
                [".java"] = java,
                [".json"] = json
            };
        }

        private static HashSet<string> Words(string spaceSeparated)
        {
            return new HashSet<string>(
                spaceSeparated.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        public static Language ForFile(string path)
        {
            string extension = Path.GetExtension(path);
            return extension != null
                && ByExtension.TryGetValue(extension, out Language language)
                    ? language
                    : null;
        }

        public static List<SyntaxToken> Tokenize(string line, Language language)
        {
            List<SyntaxToken> tokens = new List<SyntaxToken>(8);
            int length = line.Length;
            int index = 0;
            int normalStart = -1;

            void FlushNormal(int end)
            {
                if (normalStart >= 0 && end > normalStart)
                {
                    tokens.Add(new SyntaxToken(normalStart, end - normalStart, KindNormal));
                }
                normalStart = -1;
            }

            while (index < length)
            {
                char character = line[index];

                bool commentHere =
                    (language.LineComment != null
                        && character == language.LineComment[0]
                        && index + language.LineComment.Length <= length
                        && string.CompareOrdinal(
                            line, index, language.LineComment, 0,
                            language.LineComment.Length) == 0)
                    || (language.HashComment && character == '#');
                if (commentHere)
                {
                    FlushNormal(index);
                    tokens.Add(new SyntaxToken(index, length - index, KindComment));
                    return tokens;
                }

                if (character == '"' || character == '\'' || character == '`')
                {
                    FlushNormal(index);
                    int start = index;
                    index++;
                    while (index < length)
                    {
                        if (line[index] == '\\')
                        {
                            index += 2;
                            continue;
                        }
                        if (line[index] == character)
                        {
                            index++;
                            break;
                        }
                        index++;
                    }
                    if (index > length)
                    {
                        index = length;
                    }
                    tokens.Add(new SyntaxToken(start, index - start, KindString));
                    continue;
                }

                if (char.IsDigit(character))
                {
                    FlushNormal(index);
                    int start = index;
                    while (index < length
                        && (char.IsLetterOrDigit(line[index])
                            || line[index] == '.'
                            || line[index] == '_'))
                    {
                        index++;
                    }
                    tokens.Add(new SyntaxToken(start, index - start, KindNumber));
                    continue;
                }

                if (char.IsLetter(character) || character == '_')
                {
                    int start = index;
                    while (index < length
                        && (char.IsLetterOrDigit(line[index]) || line[index] == '_'))
                    {
                        index++;
                    }
                    string word = line.Substring(start, index - start);
                    if (language.Keywords.Contains(word))
                    {
                        FlushNormal(start);
                        tokens.Add(new SyntaxToken(start, index - start, KindKeyword));
                    }
                    else
                    {
                        int lookahead = index;
                        while (lookahead < length && line[lookahead] == ' ')
                        {
                            lookahead++;
                        }
                        if (lookahead < length && line[lookahead] == '(')
                        {
                            FlushNormal(start);
                            tokens.Add(new SyntaxToken(start, index - start, KindCall));
                        }
                        else if (normalStart < 0)
                        {
                            normalStart = start;
                        }
                    }
                    continue;
                }

                if (normalStart < 0)
                {
                    normalStart = index;
                }
                index++;
            }
            FlushNormal(length);
            return tokens;
        }
    }
}
