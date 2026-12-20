CREATE TABLE `Animal` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(60) NOT NULL,
  `Species` varchar(40) NOT NULL,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `Enclosure` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `Code` varchar(24) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `IX_Enclosure_Code` (`Code`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `Stay` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `AnimalId` int NOT NULL,
  `EnclosureId` int NOT NULL,
  `Start` datetime(6) NOT NULL,
  `End` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_Stay_AnimalId` (`AnimalId`),
  KEY `IX_Stay_EnclosureId` (`EnclosureId`),
  CONSTRAINT `FK_Stay_Animal_AnimalId` FOREIGN KEY (`AnimalId`) REFERENCES `Animal` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Stay_Enclosure_EnclosureId` FOREIGN KEY (`EnclosureId`) REFERENCES `Enclosure` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `ck_period` CHECK (((`End` is null) or (`End` > `Start`)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `Observation` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `StayId` int NOT NULL,
  `Note` varchar(500) NOT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_Observation_StayId` (`StayId`),
  CONSTRAINT `FK_Observation_Stay_StayId` FOREIGN KEY (`StayId`) REFERENCES `Stay` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `CareTask` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `StayId` int NOT NULL,
  `Title` varchar(120) NOT NULL,
  `Done` tinyint(1) NOT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_CareTask_StayId` (`StayId`),
  CONSTRAINT `FK_CareTask_Stay_StayId` FOREIGN KEY (`StayId`) REFERENCES `Stay` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `Sensor` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `EnclosureId` int NOT NULL,
  `Serial` varchar(32) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `IX_Sensor_Serial` (`Serial`),
  KEY `IX_Sensor_EnclosureId` (`EnclosureId`),
  CONSTRAINT `FK_Sensor_Enclosure_EnclosureId` FOREIGN KEY (`EnclosureId`) REFERENCES `Enclosure` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
CREATE TABLE `Reading` (
  `Id` int NOT NULL AUTO_INCREMENT,
  `SensorId` int NOT NULL,
  `MeasuredAt` datetime(6) NOT NULL,
  `Celsius` decimal(5,2) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `IX_Reading_SensorId_MeasuredAt` (`SensorId`,`MeasuredAt`),
  CONSTRAINT `FK_Reading_Sensor_SensorId` FOREIGN KEY (`SensorId`) REFERENCES `Sensor` (`Id`) ON DELETE RESTRICT,
  CONSTRAINT `ck_temp` CHECK ((`Celsius` between -(50) and 80))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
