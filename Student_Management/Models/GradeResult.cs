namespace Student_Management.Models;

public enum GradeResult
{
    Pending = 0,
    Pass = 1,
    Merit = 2,
    Distinction = 3,
    Fail = 4
}

public static class GradeResultExtensions
{
    public static bool IsPassed(this GradeResult result) =>
        result is GradeResult.Pass or GradeResult.Merit or GradeResult.Distinction;

    public static string ToCode(this GradeResult result) => result switch
    {
        GradeResult.Pass => "P",
        GradeResult.Merit => "M",
        GradeResult.Distinction => "D",
        GradeResult.Fail => "Fail",
        _ => "Pending"
    };
}
