#include <Arduino.h>
#include <Preferences.h>
#include <WiFi.h>
#include <WiFiClientSecure.h>
#include <HTTPClient.h>
#include <DHT.h>
#include <HX711.h>
#include <time.h>
#include "logic.h"
#if __has_include("private.h")
#include "private.h"
#else
const char *ssid="", *password="", *url="", *token="", *ca="";
const int sensorId=1;
#endif

DHT climate(4,DHT22);
HX711 cell;
Preferences prefs;
Contact door,button;
long zero=1000, raw[5];
float scale=10,tare=150;
unsigned interval=10, countRaw=0;
uint32_t opened, lastSample, lastTry;
String queueData[20];
unsigned count=0;

String slot(unsigned n){return String("q")+n;}
void enqueue(String fields){
    if(count==20){Serial.println("Buffer full");return;}
    time_t t=time(nullptr);
    if(t<1700000000){Serial.println("Waiting for UTC");return;}
    char stamp[30];struct tm utc;
    gmtime_r(&t,&utc);
    strftime(stamp,sizeof(stamp),"%Y-%m-%dT%H:%M:%SZ",&utc);
    String id=String((uint32_t)ESP.getEfuseMac(),HEX)+"-"+String(esp_random(),HEX)+"-"+String(millis());
    String record=String("{\"id\":\"")+id+"\",\"sensorId\":"+String(sensorId)+",\"measuredAt\":\""+stamp+"\","+fields+"}";
    queueData[count]=record;
    prefs.putString(slot(count).c_str(),record);
    prefs.putUInt("count",++count);
    Serial.println(record);
}
void deliver(){
    if(!count || WiFi.status()!=WL_CONNECTED || !strlen(ca))return;
    WiFiClientSecure client;client.setCACert(ca);
    HTTPClient http;
    if(!http.begin(client,url))return;
    http.setTimeout(3000);
    http.addHeader("Content-Type","application/json");
    http.addHeader("Authorization",String("Bearer ")+token);
    int status=http.POST(queueData[0]);
    http.end();
    if(status!=201 && status!=200)return;
    for(unsigned i=1;i<count;i++){
        queueData[i-1]=queueData[i];
        prefs.putString(slot(i-1).c_str(),queueData[i-1]);
    }
    prefs.putUInt("count",--count);
}
void configure(){
    if(!Serial.available())return;
    String line=Serial.readStringUntil('\n');line.trim();
    if(line=="restart")ESP.restart();
    if(line=="reset"){
        prefs.remove("zero");prefs.remove("scale");prefs.remove("tare");prefs.remove("interval");
        ESP.restart();
    }
    if(line=="status"){
        Serial.printf("WiFi=%d queue=%u door=%d interval=%u zero=%ld scale=%.2f tare=%.2f\n",
            WiFi.status()==WL_CONNECTED,count,door.stable,interval,zero,scale,tare);
        return;
    }
    long z;float k,m;unsigned sec;
    if(sscanf(line.c_str(),"set %ld %f %f %u",&z,&k,&m,&sec)==4 &&
       z>=-10000000 && z<=10000000 && k>=0.01 && k<=10000 &&
       m>=0 && m<=5000 && sec>=2 && sec<=3600){
        prefs.putLong("zero",zero=z);prefs.putFloat("scale",scale=k);
        prefs.putFloat("tare",tare=m);prefs.putUInt("interval",interval=sec);
        Serial.println("OK");
    }else Serial.println("Expected: set zero scale tare seconds | status | reset | restart");
}
void setup(){
    Serial.begin(115200);Serial.setTimeout(100);
    pinMode(18,INPUT_PULLUP);pinMode(19,INPUT_PULLUP);pinMode(2,OUTPUT);
    climate.begin();cell.begin(32,33);
    prefs.begin("iot",false);
    zero=prefs.getLong("zero",1000);scale=prefs.getFloat("scale",10);
    tare=prefs.getFloat("tare",150);interval=prefs.getUInt("interval",10);
    count=prefs.getUInt("count",0);
    for(unsigned i=0;i<count;i++)queueData[i]=prefs.getString(slot(i).c_str(),"");
    if(strlen(ssid))WiFi.begin(ssid,password);
    configTime(0,0,"pool.ntp.org","time.google.com");
}
void loop(){
    configure();
    uint32_t now=millis();
    if(door.changed(digitalRead(18)==HIGH,now)){
        if(door.stable){opened=now;enqueue("\"type\":\"open\"");}
        else enqueue(String("\"type\":\"close\",\"duration\":")+(now-opened));
    }
    if(button.changed(digitalRead(19)==LOW,now)&&button.stable)enqueue("\"type\":\"call\"");
    digitalWrite(2,door.stable || button.stable || count>0);
    if(now-lastSample+1000UL>=interval*1000UL && cell.is_ready() && countRaw<5)raw[countRaw++]=cell.read();
    if(now-lastSample>=interval*1000UL){
        lastSample=now;
        float c=climate.readTemperature(),h=climate.readHumidity();
        if(countRaw==5 && c>=-50 && c<=80 && h>=0 && h<=100){
            long water=waterGrams(raw,zero,scale,tare);
            enqueue(String("\"type\":\"sample\",\"celsius\":")+String(c,2)+
                ",\"humidity\":"+String(h,1)+",\"water\":"+water+"");
        }else Serial.println("Sensor error");
        countRaw=0;
    }
    if(now-lastTry>=3000){lastTry=now;deliver();}
    delay(5);
}
