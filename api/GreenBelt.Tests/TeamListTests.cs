using GreenBelt.Domain;
using GreenBelt.Domain.Import;

namespace GreenBelt.Tests;

public class BibBlockTests
{
    [Fact]
    public void Block_one_has_no_zero_and_later_blocks_have_fifteen_numbers()
    {
        Assert.Equal(Enumerable.Range(1, 14), BibBlocks.Block(1));
        Assert.Equal(Enumerable.Range(15, 15), BibBlocks.Block(2));
        Assert.Equal(Enumerable.Range(30, 15), BibBlocks.Block(3));
        Assert.Equal(899, BibBlocks.Block(60)[^1]);
    }

    [Fact]
    public void Free_blocks_fill_gaps_first()
    {
        // Blocks 1 and 3 are used (in part); block 2 is free, then 4 and 5.
        var free = BibBlocks.NextFree([1, 2, 31], 3);
        Assert.Equal([15, 45, 60], free.Select(b => b[0]));
    }
}

public class TeamListTests
{
    [Fact]
    public void Skips_a_header_and_blank_lines_and_trims_cells()
    {
        var rows = TeamList.Parse("Team,Category,Captain email\n Hill Runners , Open , a@example.com \n\n,,\nRiver Striders,Women\n");
        Assert.Equal(
            [
                new TeamList.Row(2, "Hill Runners", "Open", "a@example.com"),
                new TeamList.Row(5, "River Striders", "Women", ""),
            ],
            rows);
    }

    [Theory]
    [InlineData("Teamwork AC")]
    [InlineData("Team 1")]
    [InlineData("Team Hill")]
    public void Without_a_header_the_first_row_is_a_team(string name) =>
        Assert.Equal([new TeamList.Row(1, name, "Mixed", "")], TeamList.Parse($"{name},Mixed"));

    [Theory]
    [InlineData("Team name,Category")]
    [InlineData("TEAM,Category,Captain")]
    [InlineData("Club,Category,Email")]
    public void Recognises_header_spellings(string header) =>
        Assert.Empty(TeamList.Parse(header));
}
