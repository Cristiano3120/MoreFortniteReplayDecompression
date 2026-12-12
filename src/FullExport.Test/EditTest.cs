using MoreFortniteReplayDecompression.Players;
using MoreFortniteReplayDecompression.Reading;
using Xunit;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>Pairing of edit tool changes and confirmed edits (<see cref="FullExportReader.BuildEdits"/>).</summary>
public class EditTest
{
    [Fact]
    public void ConfirmationRightAfterPuttingTheToolAwayIsASuccessfulEdit()
    {
        // The confirmation is read in the same frame as the tool change, right after it
        List<EditEvent> edits = FullExportReader.BuildEdits([(10f, true), (10.2f, false)], [10.2f]);

        EditEvent edit = Assert.Single(edits);
        Assert.Equal(10f, edit.T);
        Assert.Equal(0.2f, edit.Duration!.Value, 3);
        Assert.True(edit.Successful);
    }

    [Fact]
    public void EditWithoutConfirmationWasCancelled()
    {
        List<EditEvent> edits = FullExportReader.BuildEdits([(10f, true), (11.5f, false), (20f, true), (20.1f, false)], [20.1f]);

        Assert.Equal(2, edits.Count);
        Assert.False(edits[0].Successful);
        Assert.Equal(1.5f, edits[0].Duration!.Value, 3);
        Assert.True(edits[1].Successful);
    }

    [Fact]
    public void ConfirmationWithoutToolChangeIsAnEditOfUnknownDuration()
    {
        // A quick edit can be taken out and put away between two updates of the pawn: only the confirmation is in the replay
        List<EditEvent> edits = FullExportReader.BuildEdits([(10f, true), (10.2f, false)], [5f, 10.2f]);

        Assert.Equal(2, edits.Count);
        Assert.Contains(edits, e => e.T == 5f && e.Duration is null && e.Successful);
        Assert.Contains(edits, e => e.T == 10f && e.Duration is not null && e.Successful);
    }

    [Fact]
    public void SeveralConfirmationsWithTheToolOutAreSeveralEdits()
    {
        List<EditEvent> edits = FullExportReader.BuildEdits([(10f, true), (12f, false)], [10.5f, 11.5f]);

        Assert.Equal(2, edits.Count);
        Assert.All(edits, e => Assert.True(e.Successful));
        Assert.Equal(1, edits.Count(e => e.Duration is not null));
    }

    [Fact]
    public void ToolStillOutAtTheEndOnlyCountsWhenConfirmed()
    {
        Assert.Empty(FullExportReader.BuildEdits([(10f, true)], null));

        EditEvent edit = Assert.Single(FullExportReader.BuildEdits([(10f, true)], [10.3f]));
        Assert.True(edit.Successful);
        Assert.Equal(0.3f, edit.Duration!.Value, 3);
    }
}
