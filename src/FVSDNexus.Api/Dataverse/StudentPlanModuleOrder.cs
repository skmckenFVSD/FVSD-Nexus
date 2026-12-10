using System.Globalization;
using System.Numerics;

namespace FVSDNexus.Api.Dataverse;

public static class StudentPlanModuleOrder
{
    public static IComparer<string?> Comparer { get; } = new HierarchyComparer();

    public static string? Key(string? configuredOrder, int legacyOrder) =>
        !string.IsNullOrWhiteSpace(configuredOrder) ? configuredOrder
            : legacyOrder == int.MaxValue ? null : legacyOrder.ToString(CultureInfo.InvariantCulture);

    private sealed class HierarchyComparer : IComparer<string?>
    {
        public int Compare(string? x, string? y)
        {
            var left = Parts(x);
            var right = Parts(y);
            if (left is null) return right is null ? 0 : 1;
            if (right is null) return -1;
            for (var i = 0; i < Math.Min(left.Length, right.Length); i++)
            {
                var comparison = left[i].CompareTo(right[i]);
                if (comparison != 0) return comparison;
            }
            return left.Length.CompareTo(right.Length);
        }

        private static BigInteger[]? Parts(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var parts = value.Trim().Split('-');
            if (parts.Any(part => part.Length == 0 || part.Any(c => c is < '0' or > '9'))) return null;
            return parts.Select(part => BigInteger.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        }
    }
}
