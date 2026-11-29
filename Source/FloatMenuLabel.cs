using System;

namespace DoorsExpanded
{
    public static class FloatMenuLabel
    {
        public static bool TryReplacePrefix(string label, string expectedPrefix, string replacement, out string result)
        {
            if (string.IsNullOrEmpty(expectedPrefix) || !label.StartsWith(expectedPrefix, StringComparison.Ordinal))
            {
                result = null;
                return false;
            }
            result = replacement + label.Substring(expectedPrefix.Length);
            return true;
        }
    }
}
