namespace PCShopSell.Core.Session
{
    public sealed class PartnerDateChapter
    {
        public readonly string Title, Opening;
        public readonly PartnerDateReply First, Second;

        internal PartnerDateChapter(string title, string opening, PartnerDateReply first, PartnerDateReply second)
        {
            Title = title;
            Opening = opening;
            First = first;
            Second = second;
        }

        public PartnerDateReply Reply(int choice) => choice == 0 ? First : Second;
    }

    public readonly struct PartnerDateReply
    {
        public readonly string Label, Line, Recall;

        internal PartnerDateReply(string label, string line, string recall)
        {
            Label = label;
            Line = line;
            Recall = recall;
        }
    }
}
