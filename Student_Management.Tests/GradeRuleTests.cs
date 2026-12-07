using Student_Management.Models;

namespace Student_Management.Tests;

public sealed class GradeRuleTests
{
    [Theory]
    [InlineData(GradeResult.Pass, "P", true)]
    [InlineData(GradeResult.Merit, "M", true)]
    [InlineData(GradeResult.Distinction, "D", true)]
    [InlineData(GradeResult.Fail, "Fail", false)]
    [InlineData(GradeResult.Pending, "Pending", false)]
    public void GradeResult_UsesPerSubjectResultRules(GradeResult result, string code, bool passed)
    {
        Assert.Equal(code, result.ToCode());
        Assert.Equal(passed, result.IsPassed());
    }

    [Fact]
    public void StudentGrade_DefaultsToPendingAndUnlocked()
    {
        var grade = new StudentGrade();

        Assert.Equal(GradeResult.Pending, grade.Result);
        Assert.False(grade.IsPassed);
        Assert.False(grade.IsLocked);
        Assert.Null(grade.Feedback);
    }
}
