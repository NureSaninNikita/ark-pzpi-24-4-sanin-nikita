"""Наскрізні тести; запускайте на локальній БД лабораторної №5."""
import datetime as dt
import getpass, os
import json
import time
import urllib.request
import urllib.error
import uuid

BASE = os.getenv("TEST_API","http://127.0.0.1:5085/api")
passed = 0

def call(method, path, expected, data=None, token=None):
    global passed
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = "Bearer " + token
    req = urllib.request.Request(BASE + path, data=None if data is None else json.dumps(data).encode(), headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=15) as result:
            status, body = result.status, result.read()
    except urllib.error.HTTPError as error:
        status, body = error.code, error.read()
    assert status == expected, f"{method} {path}: expected {expected}, got {status}: {body.decode(errors='replace')}"
    passed += 1
    print(f"PASS {method} {path}: {status}")
    return json.loads(body) if body and status < 400 else None

def now(offset=0):
    return (dt.datetime.now(dt.timezone.utc) + dt.timedelta(seconds=offset)).isoformat(timespec="microseconds").replace("+00:00", "Z")

def main():
    suffix = uuid.uuid4().hex[:8]
    password = "Lab3-" + uuid.uuid4().hex
    admin = call("POST", "/auth/login", 200, {"login":"admin","password":os.getenv("ADMIN_PASSWORD") or getpass.getpass("ShelterCare admin password: ")})["token"]
    call("GET", "/admin/users", 401)
    call("POST", "/auth/login", 401, {"login":"admin","password":"incorrect"})
    original = call("GET", "/admin/settings", 200, token=admin)
    try:
        def add_user(role):
            login = role + suffix
            user = call("POST", "/admin/users", 201, {"login":login,"password":password,"role":role}, admin)
            token = call("POST", "/auth/login", 200, {"login":login,"password":password})["token"]
            assert "passwordHash" not in user
            return user["id"], token
        staff_id, staff = add_user("staff")
        vol_id, vol = add_user("volunteer")
        device_id, device = add_user("device")
        call("GET","/admin/audit",403,token=vol)
        call("PUT","/admin/settings",403,{"minCelsius":18,"maxCelsius":27},vol)
        call("PUT","/admin/settings",400,{"minCelsius":30,"maxCelsius":20},admin)
        call("PUT","/admin/settings",200,{"minCelsius":18,"maxCelsius":27},admin)
        animal = call("POST","/animals",201,{"name":"Луна "+suffix,"species":"кіт"},staff)["id"]
        other = call("POST","/animals",201,{"name":"Марс "+suffix,"species":"кіт"},staff)["id"]
        e1 = call("POST","/enclosures",201,{"code":"A-"+suffix,"capacity":1},staff)["id"]
        e2 = call("POST","/enclosures",201,{"code":"B-"+suffix,"capacity":1},staff)["id"]
        s1 = call("POST","/stays/move",201,{"animalId":animal,"enclosureId":e1},staff)["id"]
        call("POST","/stays/move",409,{"animalId":other,"enclosureId":e1},staff)
        call("POST","/stays/move",409,{"animalId":animal,"enclosureId":e1},staff)
        call("PUT",f"/animals/{animal}/archive",409,token=staff)
        s2 = call("POST","/stays/move",201,{"animalId":animal,"enclosureId":e2},staff)["id"]
        assert call("GET",f"/stays/{s1}",200,token=staff)["end"] is not None
        call("POST","/observations",409,{"stayId":s1,"note":"Старий період"},vol)
        call("POST","/observations",201,{"stayId":s2,"note":"Активна"},vol)
        sensor = call("POST","/sensors",201,{"enclosureId":e2,"serial":"T-"+suffix},admin)["id"]
        first={"sensorId":sensor,"measuredAt":now(),"celsius":22}
        assert not call("POST","/readings",201,first,device)["abnormal"]
        call("POST","/readings",409,first,device)
        call("POST","/readings",400,{"sensorId":sensor,"measuredAt":now(),"celsius":90},device)
        second={"sensorId":sensor,"measuredAt":now(),"celsius":30}
        assert call("POST","/readings",201,second,device)["abnormal"]
        stat=call("GET",f"/monitoring/animals/{animal}",200,token=staff)
        assert (stat["count"],stat["min"],stat["max"],stat["average"])==(2,22,30,26), stat
        alerts=call("GET","/monitoring/queue",200,token=staff)["alerts"]
        aid=next(x["id"] for x in alerts if x["enclosureId"]==e2)
        call("PUT",f"/alerts/{aid}/resolve",200,token=staff)
        task=call("POST","/tasks",201,{"stayId":s2,"title":"Змінити воду","dueAt":now(120),"assigneeId":vol_id},staff)["id"]
        assert any(t["id"]==task for t in call("GET","/tasks",200,token=vol))
        call("PUT",f"/tasks/{task}/confirm",403,token=vol)
        call("PUT",f"/tasks/{task}/confirm",409,token=staff)
        call("PUT",f"/tasks/{task}/complete",200,token=vol)
        call("PUT",f"/tasks/{task}/complete",409,token=vol)
        assert any(t["id"]==task for t in call("GET","/monitoring/queue",200,token=staff)["unconfirmed"])
        call("PUT",f"/tasks/{task}/confirm",200,token=staff)
        assert call("GET",f"/monitoring/animals/{animal}",200,token=staff)["onTimePercent"]==100
        packet = dict(id=uuid.uuid4().hex, sensorId=sensor, measuredAt=now(), type="sample",
                      humidity=55, water=240, celsius=29)
        call("POST","/iot/events",403,packet,vol)
        assert call("POST","/iot/events",201,packet,device)["abnormal"]
        assert call("POST","/iot/events",200,packet,device)["duplicate"]
        call("POST","/iot/events",409,dict(packet,water=222),device)
        call("POST","/iot/events",400,dict(packet,humidity=101),device)
        assert call("GET",f"/monitoring/animals/{animal}",200,token=staff)["count"] == 3
        late=call("POST","/tasks",201,{"stayId":s2,"title":"Перевірити вольєр","dueAt":now(2),"assigneeId":vol_id},staff)["id"]
        time.sleep(3)
        assert any(t["id"]==late for t in call("GET","/monitoring/queue",200,token=staff)["overdue"])
        call("PUT",f"/admin/users/{vol_id}",200,{"role":"volunteer","active":False},admin)
        call("GET","/tasks",401,token=vol)
        assert any(x["action"]=="user.update" for x in call("GET","/admin/audit",200,token=admin))
        call("PUT",f"/stays/{s2}/close",200,token=staff)
        call("PUT",f"/animals/{animal}/archive",200,token=staff)
        call("POST","/stays/move",409,{"animalId":animal,"enclosureId":e1},staff)
    finally:
        call("PUT","/admin/settings",200,{"minCelsius":original["minCelsius"],"maxCelsius":original["maxCelsius"]},admin)
        call("POST","/auth/logout",204,token=admin)
    print(f"PASS: {passed} HTTP checks and business assertions")

if __name__ == "__main__":
    main()
