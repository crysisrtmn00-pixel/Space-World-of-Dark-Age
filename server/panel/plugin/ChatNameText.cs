// The text rules of a name clicked in the chat window (ChatNameClick.cs), kept apart from Unity so that they can be checked on their own:
// where the name stands in a message's first line, and what the chat input holds after the click.
using System;

namespace OpenOrbit;

static class ChatNameText
{
    const int STAMP = 19;               // the time the client writes after a name: "yyyy.MM.dd HH:mm:ss" (UIChatSystem.BuildMessageText)

    // A message's first line as TextMeshPro draws it: its characters up to the line feed (tags are no characters), one per letter
    // (UIChatSystem.BuildMessageText: the header, <space> for the company icon, " " + the time, a transparent ":", " ", "\n", the message):
    //   another pilot  "[Global] [TAG] Name 2026.12.16 10:53:44: "        your own  "2026.12.16 10:53:44 [Global] Name: "
    // -> [from, to): the characters of the name, with the "[TAG] " before it when the line has it (the clan tag; an admin's is not drawn)
    internal static bool NameRange(string head, string name, string tag, out int from, out int to)
    {
        from = to = -1;
        if (string.IsNullOrEmpty(head) || string.IsNullOrEmpty(name))
            return false;
        int end = head.Length;
        if (end > 0 && head[end - 1] == ' ')
            end--;
        if (end > 0 && head[end - 1] == ':')
            end--;
        if (end > STAMP && head[end - STAMP - 1] == ' ' && Stamp(head, end - STAMP))
            end -= STAMP + 1;
        int n = Letters(name);
        int start = end - n;
        if (start < 0)
            return false;
        // the name's letters stand right there; when they do not (a line laid out otherwise), the name's last place before that end.
        // A name drawn with other letters (small capitals, look-alikes) keeps its count of characters, so the place above stands.
        if (!Same(head, start, name))
        {
            int i = LastPlace(head, name, end);
            if (i >= 0)
            {
                start = i;
                end = i + n;
            }
        }
        from = start;
        to = end;
        if (!string.IsNullOrEmpty(tag))
        {
            int t = start - Letters(tag) - 3;
            if (t >= 0 && head[t] == '[' && head[start - 2] == ']' && head[start - 1] == ' ')
                from = t;
        }
        return true;
    }

    // The input after a click on `name`: "Name, " at its end (a space before it when the text does not end in one); the text as it was
    // when the name is in it already (Has); null when that would not fit `limit` (0: no limit)
    internal static string Append(string text, string name, int limit)
    {
        text ??= "";
        if (string.IsNullOrEmpty(name) || Has(text, name))
            return text;
        string s = text + (text.Length == 0 || Space(text[text.Length - 1]) ? "" : " ") + name + ", ";
        return limit > 0 && s.Length > limit ? null : s;
    }

    // the name written in the text as an address, any case: on its own (the start, a space, "," ";" ":" or "@" before it; the end, a
    // space, "," ":" ";" "?" "!" or a sentence's "." after it) and no word right after it ("Nick, " "nick?" "hi Nick"; not "Dark" in
    // "Dark Knight, ", not "Nick" in "Nick is here"). A name inside a longer one is not that name written (review 2026-12-19:
    // "ToxicSniper" in "-»ToxicSniper«-, ", "Viking" in "Viking-DE, ", "OxyGeN" in "OxyGeN., ", "Caps" in "Caps　, ", 26 pairs of the
    // user's roster; the server reads such a name as the longer one, bot/name_style.find), so its click still adds it
    internal static bool Has(string text, string name)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name))
            return false;
        for (int i = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = i + 1 < text.Length ? text.IndexOf(name, i + 1, StringComparison.OrdinalIgnoreCase) : -1)
        {
            if (i > 0 && !Space(text[i - 1]) && ",;:@".IndexOf(text[i - 1]) < 0)
                continue;
            int j = i + name.Length;
            if (j < text.Length && !Space(text[j]) && ",:;?!".IndexOf(text[j]) < 0
                && !(text[j] == '.' && (j + 1 >= text.Length || Space(text[j + 1]))))
                continue;                                   // more letters of a longer name ("-DE", "., ", "*", a wide space)
            while (j < text.Length && Space(text[j]))
                j++;
            if (j >= text.Length || !Word(text[j]))
                return true;
        }
        return false;
    }

    static bool Word(char c) => char.IsLetterOrDigit(c) || c == '_';

    // a space typed between words (a name keeps its own wide spaces: "Caps　", "Milky　Way")
    static bool Space(char c) => c == ' ' || c == '\t';

    // letters as TextMeshPro counts them: a surrogate pair is one
    internal static int Letters(string s)
    {
        int n = 0;
        for (int i = 0; i < s.Length; i++, n++)
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                i++;
        return n;
    }

    static bool Stamp(string s, int i)
    {
        const string FORM = "0000.00.00 00:00:00";
        for (int k = 0; k < STAMP; k++)
            if (FORM[k] == '0' ? !char.IsDigit(s[i + k]) : s[i + k] != FORM[k])
                return false;
        return true;
    }

    static bool Same(string head, int at, string name) =>
        at >= 0 && at + name.Length <= head.Length && string.Compare(head, at, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) == 0;

    static int LastPlace(string head, string name, int end)
    {
        if (end > head.Length || name.Length > end)
            return -1;
        return head.LastIndexOf(name, end - 1, end, StringComparison.OrdinalIgnoreCase) is int i && i >= 0 && i + name.Length <= end ? i : -1;
    }
}
