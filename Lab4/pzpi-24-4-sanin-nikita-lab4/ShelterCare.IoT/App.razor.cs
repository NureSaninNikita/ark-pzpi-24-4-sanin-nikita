using Microsoft.JSInterop;
using System.Net.Http.Json;
using System.Text.Json;

namespace ShelterCare.IoT;

public partial class App
{
    record User(int Id,string Login,string Role);
    record Session(string Token,User User);
    record Sensor(int Id,string Serial,string Code);
    record Created(int Id);
    User? user;
    List<Sensor> sensors=[];
    List<Event> history=[],queue=[];
    Event? last;
    Contact contact=new();
    string login="admin",password="",error="",status="Онлайн",code="",serial="";
    string raw="4998, 5000, 5002, 9800, 4999",ssid="";
    bool busy,sending,switching,running,online=true;
    int sensor,zero,interval,median;
    decimal temperature=22,humidity=55,scale,tare;
    Config config=new();
    readonly CancellationTokenSource stop=new();
    long next;
    string Key(string kind)=>$"shelter.{user!.Id}.{sensor}.{kind}";
    async Task Store<T>(string kind,T value) =>
        await JS.InvokeVoidAsync("localStorage.setItem",Key(kind),JsonSerializer.Serialize(value));
    async Task<T> Read<T>(string kind,T fallback)
    {
        var json=await JS.InvokeAsync<string?>("localStorage.getItem",Key(kind));
        return json==null?fallback:JsonSerializer.Deserialize<T>(json)??fallback;
    }
    static string Title(string type)=>type switch {
        "sample"=>"Вимірювання","open"=>"Двері відчинено","close"=>"Двері зачинено",_=>"Виклик"};
    protected override void OnInitialized(){_=TimerLoop();}
    async Task TimerLoop()
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1));
        try{
            while(await timer.WaitForNextTickAsync(stop.Token)){
                if(user==null || sensor==0 || busy || switching || sending)continue;
                if(running && Environment.TickCount64>=next){
                    next=Environment.TickCount64+1000L*config.Interval;
                    await Sample();
                }else if(online && queue.Count>0)await Sync();
                else continue;
                await InvokeAsync(StateHasChanged);
            }
        }catch(OperationCanceledException){}
    }
    public void Dispose(){stop.Cancel();stop.Dispose();}
    async Task Login()
    {
        busy=true;error="";
        try{
            using var response=await Http.PostAsJsonAsync("api/auth/login",new {login,password});
            if(!response.IsSuccessStatusCode){error="Перевірте логін і пароль.";return;}
            var session=(await response.Content.ReadFromJsonAsync<Session>())!;
            if(session.User.Role is not ("admin" or "device")){error="Потрібна роль admin або device.";return;}
            Http.DefaultRequestHeaders.Authorization=new("Bearer",session.Token);
            user=session.User;online=true;
            sensors=await Http.GetFromJsonAsync<List<Sensor>>("api/iot/sensors")??[];
            await Select(sensors.FirstOrDefault()?.Id??0);
        }catch(Exception ex){error="Помилка входу або читання датчиків. "+ex.Message;}
        finally{busy=false;password="";}
    }
    async Task Logout()
    {
        if(sending || switching){error="Дочекайтеся завершення операції.";return;}
        running=false;busy=true;
        try{await Http.PostAsync("api/auth/logout",null);}catch(HttpRequestException){}catch(TaskCanceledException){}
        Http.DefaultRequestHeaders.Authorization=null;
        sensor=0;user=null;queue=[];history=[];error="";busy=false;
    }
    async Task Register()
    {
        busy=true;error="";
        try{
            using var r=await Http.PostAsJsonAsync("api/iot/register",new {code,serial});
            if(!r.IsSuccessStatusCode){error="Перевірте коди. Вольєр і номер мають бути унікальними.";return;}
            int id=(await r.Content.ReadFromJsonAsync<Created>())!.Id;
            sensors=await Http.GetFromJsonAsync<List<Sensor>>("api/iot/sensors")??[];
            code=serial="";
            await Select(id);
        }catch(Exception ex){error=ex.Message;}finally{busy=false;}
    }
    async Task ChangeSensor(Microsoft.AspNetCore.Components.ChangeEventArgs e)
    {
        if(int.TryParse(e.Value?.ToString(),out var id))await Select(id);
    }
    async Task Select(int id)
    {
        sensor=id;history=[];queue=[];last=null;contact=new();median=0;
        if(id==0)return;
        await Restart();
    }
    void Edit(Config c)
    {
        config=c;zero=c.Zero;scale=c.Scale;tare=c.Tare;interval=c.Interval;ssid=c.Ssid;
        next=Environment.TickCount64+interval*1000L;
    }
    async Task Save()
    {
        var c=new Config(zero,scale,tare,interval,ssid);
        if(!c.Valid()){error="Перевірте параметри. Коефіцієнт 0,01–10000, інтервал 2–3600 с.";return;}
        await Store("config",c);Edit(c);error="";status="Збережено";
    }
    async Task Reset(){running=false;Edit(new());await Save();}
    async Task Restart()
    {
        running=false;last=null;median=0;error="";
        Edit(await Read("config",new Config()));
        queue=await Read("queue",new List<Event>());
        if(online)await Sync();
    }
    async Task Network(){online=!online;if(online)await Sync();}
    void ToggleAuto(){running=!running;next=Environment.TickCount64+config.Interval*1000L;}
    async Task Sample()
    {
        if(!Device.Climate(temperature,humidity)){error="Хибна температура або вологість.";return;}
        try{
            var result=Device.Weigh(config,raw.Split(',').Select(int.Parse).ToArray());
            median=result.Median;
            last=Device.Create(sensor,"sample") with {Celsius=temperature,Humidity=humidity,Water=result.Water};
            await Add(last);
        }catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException){
            error="Потрібно п’ять цілих відліків через кому.";
        }
    }
    async Task Call()=>await Add(Device.Create(sensor,"call"));
    async Task Door()
    {
        switching=true;
        try{
            var open=!contact.Open;
            contact.Update(open,Environment.TickCount64);
            await Task.Delay(65);
            var duration=contact.Update(open,Environment.TickCount64);
            if(duration!=null)await Add(Device.Create(sensor,open?"open":"close") with {Duration=open?null:duration});
        }finally{switching=false;}
    }
    async Task Add(Event item)
    {
        if(queue.Count>=100){error="Черга заповнена. Відновіть зв’язок.";return;}
        error="";queue.Add(item);
        await Store("queue",queue);
        if(online)await Sync();
    }
    async Task Sync()
    {
        if(sending || !online || sensor==0)return;
        sending=true;status="Онлайн";error="";
        try{
            while(queue.Count>0){
                using var r=await Http.PostAsJsonAsync("api/iot/events",queue[0]);
                status="HTTP "+(int)r.StatusCode;
                if(!r.IsSuccessStatusCode){
                    error=status+" · Запис залишено в черзі. Перевірте сесію та датчик.";
                    if((int)r.StatusCode<500)online=false;
                    return;
                }
                queue.RemoveAt(0);
                await Store("queue",queue);
            }
            history=await Http.GetFromJsonAsync<List<Event>>($"api/iot/events?sensorId={sensor}")??[];
        }catch(Exception ex){error="Не вдалося синхронізувати. "+ex.Message;}
        finally{sending=false;}
    }
}
