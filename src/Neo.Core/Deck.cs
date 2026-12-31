namespace Neo.Core;

internal sealed class Deck
{
    private readonly List<ActionCard> draw;
    private readonly List<ActionCard> discard;
    private readonly List<ActionCard> hand;
    private uint randomState;

    public Deck(IEnumerable<ActionCard> cards, uint seed)
    {
        randomState = seed;
        draw = cards.ToList();
        discard = [];
        hand = [];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var card in draw)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(card.InstanceId);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(card.DurationTicks);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(card.Range);
            if (!ids.Add(card.InstanceId))
                throw new ArgumentException("牌实例 ID 重复", nameof(cards));
        }
        DrawHand();
    }

    public Deck(Deck original)
    {
        draw = [.. original.draw];
        discard = [.. original.discard];
        hand = [.. original.hand];
        randomState = original.randomState;
    }

    public IReadOnlyList<ActionCard> Hand => hand;
    public int DrawCount => draw.Count;
    public int DiscardCount => discard.Count;

    public ActionCard? Find(string id) => hand.Find(card => card.InstanceId == id);
    public void Reserve(ActionCard card) => hand.Remove(card);
    public void Return(ActionCard card) => hand.Add(card);
    public void Discard(ActionCard card) => discard.Add(card);

    public void DiscardHand()
    {
        discard.AddRange(hand);
        hand.Clear();
    }

    public void DrawHand()
    {
        while (hand.Count < 5)
        {
            if (draw.Count == 0)
            {
                if (discard.Count == 0)
                    break;
                draw.AddRange(discard);
                discard.Clear();
                Shuffle();
            }
            hand.Add(draw[0]);
            draw.RemoveAt(0);
        }
    }

    private void Shuffle()
    {
        // 局内独立的 32 位线性同余序列。固定整数运算便于复制状态、重放洗牌。
        for (int i = draw.Count - 1; i > 0; i--)
        {
            randomState = unchecked(1664525u * randomState + 1013904223u);
            int j = (int)(((ulong)randomState * (uint)(i + 1)) >> 32);
            (draw[i], draw[j]) = (draw[j], draw[i]);
        }
    }
}
