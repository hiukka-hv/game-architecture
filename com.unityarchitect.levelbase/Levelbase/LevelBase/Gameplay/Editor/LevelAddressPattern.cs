using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Finds the address format a set of level addresses shares, such as 'Level{0}' for Level1..Level120, or
    /// 'Level{0:000}' when every number is zero-padded to one width. Stateless; editor only.
    /// </summary>
    public static class LevelAddressPattern
    {
        private static readonly Regex Numbered = new Regex(@"^(?<head>.*?)(?<number>\d+)(?<tail>\D*)$");

        public static bool TryDetect(IReadOnlyCollection<string> addresses, out string format, out int count)
        {
            format = null;
            count = 0;
            Match[] matches = addresses.Select(address => Numbered.Match(address ?? string.Empty)).ToArray();
            if (matches.Length == 0 || matches.Any(match => !match.Success))
            {
                return false;
            }

            string head = matches[0].Groups["head"].Value;
            string tail = matches[0].Groups["tail"].Value;
            if (matches.Any(match => match.Groups["head"].Value != head || match.Groups["tail"].Value != tail))
            {
                return false;
            }

            string[] numbers = matches.Select(match => match.Groups["number"].Value).ToArray();
            int width = numbers[0].Length;
            bool padded = numbers.Any(number => number.Length > 1 && number[0] == '0') &&
                numbers.All(number => number.Length == width);
            string escapedHead = head.Replace("{", "{{").Replace("}", "}}");
            string escapedTail = tail.Replace("{", "{{").Replace("}", "}}");
            format = escapedHead + (padded ? "{0:" + new string('0', width) + "}" : "{0}") + escapedTail;
            count = numbers.Max(number => int.Parse(number, System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
    }
}
