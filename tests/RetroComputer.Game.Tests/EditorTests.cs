using System.Collections.Immutable;
using System.Text.Json.Nodes;
using RetroComputer.Game.Logic;
using RetroComputer.Game.Persistence;

namespace RetroComputer.Game.Tests;

/// <summary>The Editor's image in the career: written and filled by command, refused outside it, saved with the career.</summary>
public sealed class EditorTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_new_career_s_image_is_32_KiB_erased_to_FF()
    {
        var snapshot = new LoopDriver(new Career()).Slice();

        Assert.Equal(EditorImage.Size, snapshot.Career.Editor.Length);
        Assert.Equal(32_768, EditorImage.Size);
        Assert.All(snapshot.Career.Editor, value => Assert.Equal(0xFF, value));
    }

    [Fact]
    public void Writing_puts_the_bytes_at_the_offset_and_filling_sets_every_byte()
    {
        var driver = new LoopDriver(new Career());

        driver.Send(id => new FillEditorImage(id, 0xEA));
        driver.Send(id => new WriteEditorBytes(id, 0x7FFC, [0x00, 0x80]));
        var snapshot = driver.Slice();

        var image = snapshot.Career.Editor;
        Assert.Equal([0xEA, 0xEA, 0xEA, 0xEA, 0x00, 0x80, 0xEA, 0xEA], image[0x7FF8..]);
        Assert.Equal(EditorImage.Size - 2, image.Count(value => value == 0xEA));
        Assert.DoesNotContain(driver.Events(), e => e is Rejected);
    }

    [Theory]
    [InlineData(0x7FFF, 2)]
    [InlineData(0x8000, 1)]
    [InlineData(-1, 1)]
    public void Bytes_that_do_not_all_fit_in_the_image_are_refused_and_none_is_written(int offset, int count)
    {
        var driver = new LoopDriver(new Career());
        var before = driver.Slice().Career;

        var refused = driver.Send(id => new WriteEditorBytes(id, offset, [.. Enumerable.Repeat((byte)0x42, count)]));
        var after = driver.Slice().Career;

        var rejected = Assert.Single(driver.Events().OfType<Rejected>());
        Assert.Equal(refused, rejected.CommandId);
        Assert.Equal(RejectionKeys.OutsideEditorImage, rejected.MessageKey);
        Assert.Equal(EventArgument.Integer("offset", offset), rejected.Argument("offset"));
        Assert.Equal(EventArgument.Integer("count", count), rejected.Argument("count"));
        Assert.Equal(before.Version, after.Version);
        Assert.All(after.Editor, value => Assert.Equal(0xFF, value));
    }

    [Fact]
    public void The_summary_shares_the_image_until_a_write_changes_it()
    {
        var driver = new LoopDriver(TestParts.Career());
        var first = driver.Slice().Career;

        driver.Send(id => new Buy(id, TestParts.Wire.Id, null, 1));
        var bought = driver.Slice().Career;
        driver.Send(id => new WriteEditorBytes(id, 0, [0xFF]));
        var unchanged = driver.Slice().Career;
        driver.Send(id => new WriteEditorBytes(id, 0, [0xA9]));
        var written = driver.Slice().Career;

        Assert.True(first.Editor == bought.Editor, "Another change shares the image.");
        Assert.Equal(bought.Version, unchanged.Version);
        Assert.True(written.Version > unchanged.Version);
        Assert.False(written.Editor == unchanged.Editor);
        Assert.Equal(0xA9, written.Editor[0]);
    }

    [Fact]
    public void Writing_the_image_does_not_touch_the_build()
    {
        var driver = new LoopDriver(new Career());
        var topology = driver.Slice().Topology;

        driver.Send(id => new FillEditorImage(id, 0xEA));

        Assert.Same(topology, driver.Slice().Topology);
    }

    [Fact]
    public void The_image_makes_the_round_trip_of_the_save_and_is_left_out_while_erased()
    {
        var data = new DataFolder(_folder.Path);
        var career = new Career();
        data.SaveCareer("erased", career, TestParts.Registry(), Noon);
        career.Editor.Fill(0xEA);
        career.Editor.Write(0x7FFC, [0x00, 0x80]);
        data.SaveCareer("written", career, TestParts.Registry(), Noon);

        var loaded = data.LoadCareer("written", TestParts.Registry()).Editor;

        Assert.Equal(career.Editor.Bytes.ToArray(), loaded.Bytes.ToArray());
        Assert.True(data.LoadCareer("erased", TestParts.Registry()).Editor.IsErased);
        Assert.False(JsonNode.Parse(File.ReadAllText(data.CareerFile("erased")))!.AsObject().ContainsKey("editor"));
        var saved = (string)JsonNode.Parse(File.ReadAllText(data.CareerFile("written")))!["editor"]!;
        Assert.Equal(career.Editor.Bytes.ToArray(), Convert.FromBase64String(saved));
    }

    [Theory]
    [InlineData("6gCA")]
    [InlineData("not base 64")]
    public void A_saved_image_of_the_wrong_size_refuses_the_career_as_unreadable(string saved)
    {
        var data = new DataFolder(_folder.Path);
        data.SaveCareer("career-1", new Career(), TestParts.Registry(), Noon);
        var path = data.CareerFile("career-1");
        var file = JsonNode.Parse(File.ReadAllText(path))!;
        file["editor"] = saved;
        File.WriteAllText(path, file.ToJsonString());
        File.Delete(path + ".bak");

        var refused = Assert.Throws<SaveRefusedException>(() => data.LoadCareer("career-1", TestParts.Registry()));

        Assert.Equal(RejectionKeys.SaveUnreadable, refused.MessageKey);
    }

    [Fact]
    public void Writing_the_image_is_saved_with_the_career()
    {
        var data = new DataFolder(_folder.Path);
        var driver = LoopDriver.WithoutCareer(data: data);
        driver.Send(id => new NewCareer(id));
        driver.Slice();
        driver.Send(id => new WriteEditorBytes(id, 0x10, ImmutableArray.Create<byte>(0x4C)));
        driver.Slice();

        driver.Loop.Quit();

        var careerId = Assert.Single(data.ListCareers()).Id;
        Assert.Equal(0x4C, data.LoadCareer(careerId, TestParts.Registry()).Editor.Bytes[0x10]);
    }
}
