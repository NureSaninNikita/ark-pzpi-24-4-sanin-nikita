int passed = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    Console.WriteLine("PASS: " + description);
    passed++;
}
Check(!BusinessRules.IsOutside(18,18,27),"lower inclusive");
Check(!BusinessRules.IsOutside(27,18,27),"upper inclusive");
Check(BusinessRules.IsOutside(17.99m,18,27),"below range");
Check(BusinessRules.IsOutside(27.01m,18,27),"above range");
Check(BusinessRules.HasSpace(0,1),"free enclosure");
Check(!BusinessRules.HasSpace(1,1),"full enclosure");
Check(BusinessRules.Temperature([22m,30m])==(22m,30m,26m),"min max mean");
Check(BusinessRules.Temperature([])==(null,null,null),"empty series");
Check(BusinessRules.OnTimePercent(2,3)==66.67m,"on-time percentage");
Check(BusinessRules.OnTimePercent(0,0)==null,"no completed tasks");
Console.WriteLine($"PASS: {passed} checks");
