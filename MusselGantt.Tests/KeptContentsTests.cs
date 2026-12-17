namespace MusselGantt;

using MusselGantt.Internal;

public sealed class KeptContentsTests
{
    [Fact]
    public void ContentsStayWhileTheirInputsAndTheOptionsAreTheSame()
    {
        var contents = new KeptContents<string, int, string>();
        Assert.True(contents.Begin("first", "options"));
        Assert.False(contents.TryKeep("a", 1, out _));
        contents.Add("a", 1, "one");
        Assert.True(contents.TryGet("a", out _));
        Assert.False(contents.Begin("first", "options"));

        Assert.True(contents.Begin("second", "options"));
        Assert.False(contents.TryGet("a", out _));
        Assert.False(contents.TryKeep("a", 2, out _));
        Assert.True(contents.TryKeep("a", 1, out var kept));
        Assert.Equal("one", kept);

        Assert.True(contents.Begin("third", "others"));
        Assert.False(contents.TryKeep("a", 1, out _));
    }

    [Fact]
    public void EqualContentsMadeAgainKeepTheirInstance()
    {
        var contents = new KeptContents<string, int, string>();
        contents.Begin("first", "options");
        var made = contents.Add("a", 1, new string('x', 3));
        contents.Begin("second", "others");
        Assert.Same(made, contents.Add("a", 2, new string('x', 3)));
    }

    [Fact]
    public void ContentsStayWhenNothingWasDrawnInBetween()
    {
        var contents = new KeptContents<string, int, string>();
        contents.Begin("first", "options");
        contents.Add("a", 1, "one");
        contents.Begin("second", "options");
        contents.Begin("third", "options");
        Assert.True(contents.TryKeep("a", 1, out _));

        contents.Begin("fourth", "others");
        contents.Begin("fifth", "options");
        Assert.False(contents.TryKeep("a", 1, out _));
    }
}
