using Ghost.Core.Checks;

var outcomes = CoreChecks.Run();
foreach (var outcome in outcomes)
{
    if (outcome.Passed) Console.WriteLine($"PASS {outcome.Name}");
    else Console.Error.WriteLine($"FAIL {outcome.Name}: {outcome.Detail}");
}

var failed = outcomes.Count(o => !o.Passed);
Console.WriteLine($"{outcomes.Count - failed}/{outcomes.Count} checks passed.");
return failed == 0 ? 0 : 1;
