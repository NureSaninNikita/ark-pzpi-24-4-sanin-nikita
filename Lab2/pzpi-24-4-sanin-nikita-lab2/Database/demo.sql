-- Виконати перед першим запуском, якщо БД ще немає.
CREATE DATABASE IF NOT EXISTS sheltercare CHARACTER SET utf8mb4;
USE sheltercare;

-- Після запуску сервера виконувати запити окремо.
SHOW TABLES;
SELECT * FROM Animal;
SELECT * FROM Enclosure;
SELECT * FROM Stay;
SELECT * FROM Observation;
SELECT * FROM CareTask;
SELECT * FROM Sensor;
SELECT * FROM Reading;

-- Вимірювання у вольєрі під час розміщення тварини.
SELECT a.Name, e.Code, s.Start, s.End, r.MeasuredAt, r.Celsius
FROM Stay AS s
JOIN Animal AS a ON a.Id = s.AnimalId
JOIN Enclosure AS e ON e.Id = s.EnclosureId
JOIN Sensor AS d ON d.EnclosureId = e.Id
JOIN Reading AS r ON r.SensorId = d.Id
WHERE r.MeasuredAt >= s.Start AND (s.End IS NULL OR r.MeasuredAt < s.End)
ORDER BY r.MeasuredAt;
