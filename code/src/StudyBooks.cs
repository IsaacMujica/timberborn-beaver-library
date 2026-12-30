using System;
using System.Globalization;
using System.IO;
namespace BeaverLibrary
{
    internal static class StudyGood
    {
        // Resolve once per building during initialization; no strings or enumerators on stock/XP hot paths.
        internal static string ForTemplate(string template) =>
            template != null && template.EndsWith(".IronTeeth", StringComparison.Ordinal) ? "BL_Manual" : "Book";
        internal static string EmptyLocKey(string goodId) => goodId == "BL_Manual" ? "BL.Study.NoManuals" : "BL.Study.NoBooks";
    }
    // Fractional book debt belongs to a building, never to an individual reader.
    public sealed class StudyBooks
    {
        public const double XpPerBook = 150;
        public double Debt { get; private set; }
        public double Credit(double requestedXp, int availableBooks, Action<int> takeBooks)
        {
            if (double.IsNaN(requestedXp) || double.IsInfinity(requestedXp) || requestedXp < 0 || availableBooks < 0)
                throw new ArgumentOutOfRangeException(nameof(requestedXp));
            if (availableBooks == 0 || requestedXp == 0) return 0;
            double earned = Math.Min(requestedXp, Math.Max(0, (availableBooks - Debt) * XpPerBook));
            double nextDebt = Debt + earned / XpPerBook;
            int whole = Math.Min(availableBooks, (int)Math.Floor(nextDebt + 1e-12));
            // Commit before the take: it raises the stock event, and a payment made inside that event must see the new debt.
            double before = Debt;
            Debt = Math.Max(0, nextDebt - whole);
            if (whole > 0)
                try { takeBooks(whole); }
                catch { Debt = before; throw; }
            return earned;
        }
        public string Encode() => Debt.ToString("R", CultureInfo.InvariantCulture);
        public static StudyBooks Decode(string encoded)
        {
            if (!double.TryParse(encoded, NumberStyles.Float, CultureInfo.InvariantCulture, out double debt)
                || double.IsNaN(debt) || double.IsInfinity(debt) || debt < 0 || debt >= 1)
                throw new InvalidDataException("Invalid Library book debt");
            return new StudyBooks { Debt = debt };
        }
    }
}
