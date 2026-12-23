using ShelterCare.IoT;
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
int[] raw=[4998,5000,5002,9800,4999];
Check(Device.Weigh(new Config(),raw)==(5000,250),"median and water");
Check(Device.Weigh(new Config(Tare:200),raw).Water==200,"calibration");
Check(Device.Weigh(new Config(Tare:500),raw).Water==0,"negative water clamped");
Check(!new Config(Scale:0).Valid(),"reject scale zero");
Check(!new Config(Interval:1).Valid(),"reject short interval");
Check(!new Config(Ssid:" ").Valid(),"reject empty SSID");
Check(!Device.Climate(25,101),"humidity out of range");
Check(Device.Climate(-50,100),"climate boundaries");
var door=new Contact();
door.Update(true,0);door.Update(false,10);door.Update(true,40);
Check(door.Update(true,89)==null,"bounce");
Check(door.Update(true,90)==0 && door.Open,"stable open");
door.Update(false,1040);
Check(door.Update(false,1090)==1000 && !door.Open,"open duration");
Check(Device.Create(1,"call").Id!=Device.Create(1,"call").Id,"different event IDs");
Console.WriteLine($"PASS: {passed} checks");

if (!Console.IsInputRedirected)
{
    Console.WriteLine("Натисніть Enter для завершення...");
    Console.ReadLine();
}
