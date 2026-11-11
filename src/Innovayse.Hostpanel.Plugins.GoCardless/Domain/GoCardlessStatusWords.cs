using System.Text;

namespace Innovayse.Hostpanel.Plugins.GoCardless.Domain;

/// <summary>
/// Reads GoCardless's lower-case, underscore separated status words into this plugin's enums. A word is understood only
/// when it is exactly the snake case spelling of a member of the enum, so nothing else is ever read as a status.
/// </summary>
internal static class GoCardlessStatusWords
{
    /// <summary>The name of the member every status enum uses for a word it does not understand.</summary>
    private const string UnknownMember = "Unknown";

    /// <summary>The separator GoCardless puts between the words of a status.</summary>
    private const char WordSeparator = '_';

    /// <summary>
    /// Reads a status word such as <c>paid_out</c> into the enum member named <c>PaidOut</c>. The word
    /// must match the spelling exactly: a word with a different case, with spaces around it, with a sign,
    /// a number, or several words in a list is not understood and answers <paramref name="unknown"/>, so
    /// a status GoCardless adds later never throws and never counts as success.
    /// </summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    /// <param name="raw">The status word as GoCardless sent it; may be <see langword="null"/>.</param>
    /// <param name="unknown">The member to answer for a word that is not understood.</param>
    /// <returns>The member that names the word, or <paramref name="unknown"/>.</returns>
    public static TEnum Parse<TEnum>(string? raw, TEnum unknown)
        where TEnum : struct, Enum
    {
        return raw is not null && Words<TEnum>.ByWord.TryGetValue(raw, out var value) ? value : unknown;
    }

    /// <summary>
    /// Writes a member name in the snake case GoCardless uses, for example <c>PaidOut</c> as <c>paid_out</c>.
    /// </summary>
    /// <param name="memberName">The member name in Pascal case.</param>
    /// <returns>The status word.</returns>
    private static string ToWord(string memberName)
    {
        var word = new StringBuilder(memberName.Length + 4);
        for (var i = 0; i < memberName.Length; i++)
        {
            if (char.IsUpper(memberName[i]) && i > 0)
            {
                word.Append(WordSeparator);
            }

            word.Append(char.ToLowerInvariant(memberName[i]));
        }

        return word.ToString();
    }

    /// <summary>The words of one enum, built once from its members.</summary>
    /// <typeparam name="TEnum">The status enum.</typeparam>
    private static class Words<TEnum>
        where TEnum : struct, Enum
    {
        /// <summary>The member each exact word stands for; the <c>Unknown</c> member has no word.</summary>
        public static readonly IReadOnlyDictionary<string, TEnum> ByWord = Build();

        /// <summary>Builds the dictionary from the members of the enum.</summary>
        /// <returns>The members by their snake case word.</returns>
        private static Dictionary<string, TEnum> Build()
        {
            var words = new Dictionary<string, TEnum>(StringComparer.Ordinal);
            foreach (var member in Enum.GetValues<TEnum>())
            {
                var name = member.ToString();
                if (name != UnknownMember)
                {
                    words[ToWord(name)] = member;
                }
            }

            return words;
        }
    }
}
