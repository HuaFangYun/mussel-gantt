namespace MusselGantt.Internal;

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

internal static class BindingItems
{
    public static void RequireConstructor<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TItem>(Func<TItem>? create)
    {
        if ((create is null) && (typeof(TItem).GetConstructor(Type.EmptyTypes) is null))
        {
            throw new InvalidOperationException($"{typeof(TItem).Name} needs a parameterless constructor, or set Create to make new items.");
        }
    }

    public static TItem New<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TItem>(Func<TItem>? create)
    {
        if (create is not null)
        {
            return create();
        }

        try
        {
            return Activator.CreateInstance<TItem>();
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    public static bool[] LongestIncreasing(int[] values)
    {
        var tails = new List<int>();
        var previous = new int[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            var low = 0;
            var high = tails.Count;
            while (low < high)
            {
                var middle = (low + high) / 2;
                (low, high) = values[tails[middle]] < values[i] ? (middle + 1, high) : (low, middle);
            }

            previous[i] = low > 0 ? tails[low - 1] : -1;
            tails.RemoveRange(low, Math.Min(1, tails.Count - low));
            tails.Insert(low, i);
        }

        var result = new bool[values.Length];
        for (var i = tails.Count > 0 ? tails[^1] : -1; i >= 0; i = previous[i])
        {
            result[i] = true;
        }

        return result;
    }
}
