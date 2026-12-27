using ChRM.Domain.Bands;
using ChRM.Domain.Common;

namespace ChRM.UnitTests.Domain;

public class BandRotationTests
{
    private static readonly DateOnly Start = new(2027, 1, 3);
    private static readonly BandSlot A = new(Guid.CreateVersion7(), "A");
    private static readonly BandSlot B = new(Guid.CreateVersion7(), "B");
    private static readonly BandSlot C = new(Guid.CreateVersion7(), "C");

    [Fact]
    public void Bands_repeat_without_end_and_only_on_sundays()
    {
        var plan = new BandPlan([BandRotation.Create(Start, [A, B, C])], []);

        Assert.Equal(["A", "B", "C", "A"], plan.Between(Start.AddDays(-14), Start.AddDays(21)).Select(t => t.Band.Name));
        Assert.Equal("B", plan.On(Start.AddDays(7 * 3001))?.Name);
        Assert.Null(plan.On(Start.AddDays(-7)));
        Assert.Null(plan.On(Start.AddDays(1)));
    }

    [Fact]
    public void New_rotation_changes_only_sundays_from_its_start()
    {
        var plan = new BandPlan([BandRotation.Create(Start, [A, B, C]), BandRotation.Create(Start.AddDays(14), [B, A])], []);

        Assert.Equal(["A", "B", "B", "A", "B"], plan.Between(Start, Start.AddDays(28)).Select(t => t.Band.Name));
    }

    [Fact]
    public void Swapped_sunday_does_not_move_the_others()
    {
        var plan = new BandPlan(
            [BandRotation.Create(Start, [A, B, C])], [BandRotationChange.Create(Start, C), BandRotationChange.Create(Start.AddDays(14), A)]);

        Assert.Equal(["C", "B", "A", "A"], plan.Between(Start, Start.AddDays(21)).Select(t => t.Band.Name));
        Assert.Equal("A", plan.Regular(Start)?.Name);
    }

    [Fact]
    public void Rotation_starts_on_sunday_and_has_each_band_once()
    {
        Assert.Throws<DomainException>(() => BandRotation.Create(Start.AddDays(1), [A]));
        Assert.Throws<DomainException>(() => BandRotation.Create(Start, [A, A]));
        Assert.Null(new BandPlan([BandRotation.Create(Start, [])], []).On(Start));
    }
}
