namespace BrowserSearch.Index;

public static class SimHash
{
    public static ulong Compute(IEnumerable<string> tokens)
    {
        var vector = new int[64];
        var any = false;

        foreach (var token in tokens)
        {
            any = true;
            var hash = Fnv1a64(token);
            for (var bit = 0; bit < 64; bit++)
            {
                if ((hash & (1UL << bit)) != 0)
                    vector[bit]++;
                else
                    vector[bit]--;
            }
        }

        if (!any)
            return 0;

        ulong result = 0;
        for (var bit = 0; bit < 64; bit++)
        {
            if (vector[bit] > 0)
                result |= 1UL << bit;
        }

        return result;
    }

    public static int HammingDistance(ulong a, ulong b) =>
        System.Numerics.BitOperations.PopCount(a ^ b);

    private static ulong Fnv1a64(string value)
    {
        const ulong offset = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        var hash = offset;
        foreach (var c in value)
        {
            hash ^= c;
            hash *= prime;
        }
        return hash;
    }
}
