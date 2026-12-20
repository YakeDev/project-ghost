using Ghost.Core.Station;
using Xunit;

namespace Ghost.Core.Tests;

public class CoursesTests
{
    [Fact]
    public void EveryLessonIsCompleteAndWellFormed()
    {
        Assert.True(Courses.All.Count >= 18);
        Assert.Equal(Courses.All.Count, Courses.All.Select(l => l.Id).Distinct().Count());
        foreach (var l in Courses.All)
        {
            Assert.Contains(l.Module, Courses.Modules);
            Assert.True(l.Sections.Count >= 3, l.Id);
            Assert.True(l.KeyPoints.Count >= 2, l.Id);
            Assert.True(l.Quiz.Count >= 2, l.Id);
            Assert.All(l.Quiz, q => Assert.InRange(q.Answer, 0, q.Options.Count - 1));
            Assert.All(l.Missions, m => Assert.Contains(MissionCatalog.All, d => d.Id == m));
        }
        foreach (var module in Courses.Modules) Assert.Contains(Courses.All, l => l.Module == module);
    }

    [Fact]
    public void EveryMissionHasAtLeastTwoLessons()
    {
        foreach (var d in MissionCatalog.All) Assert.True(Courses.For(d.Id).Count >= 2, d.Id);
    }

    [Fact]
    public void EveryTryCommandWorksOnTheStationTerminal()
    {
        var home = new HomeStation("KERA-7", new[] { "OP-01" }, DateTime.Now);
        foreach (var command in Courses.All.SelectMany(l => l.Try))
            Assert.True(home.Execute(command).IsSuccess, command + " → " + home.Execute(command).Output);
    }

    [Fact]
    public void QuizzesRecordReadingAndMastery()
    {
        var p = new OperatorProfile();
        var lesson = Courses.Get("authlog")!;
        Courses.Read(p, lesson);
        Assert.Contains("authlog", p.Lessons);
        Assert.False(Courses.Answer(p, lesson, lesson.Quiz.Select(q => (q.Answer + 1) % q.Options.Count).ToArray()));
        Assert.Empty(p.LessonsMastered);
        Assert.True(Courses.Answer(p, lesson, lesson.Quiz.Select(q => q.Answer).ToArray()));
        Assert.False(Courses.Answer(p, lesson, lesson.Quiz.Select(q => q.Answer).ToArray()));
        foreach (var l in Courses.All.Take(5)) Courses.Answer(p, l, l.Quiz.Select(q => q.Answer).ToArray());
        Assert.Contains(SystemProgress.Award(p, DateTime.Now), a => a.Id == "studieux");
        Assert.Equal(p.LessonsMastered, OperatorProfile.Deserialize(p.Serialize()).LessonsMastered);
    }
}
