-- ============================================================
-- Register Workers from Excel data
--
-- Usage:
--   1. Generate VALUES rows in Excel (see the formula below).
--   2. Paste them into the INSERT INTO #Src section, replacing the sample row.
--   3. Run with ROLLBACK first and check the result sets.
--   4. If everything looks right, change ROLLBACK to COMMIT and run again.
--
-- Rules:
--   - Rows whose WorkerNumber already exists are skipped (not updated).
--   - Name is optional (NULL allowed). Empty strings are converted to NULL.
--   - Do not put GO in this script (it must run as a single batch).
--
-- Excel formula (A=WorkerNumber (number), B=Name (may be empty)):
--   ="("&A2&","&IF(B2="","NULL","N'"&SUBSTITUTE(B2,"'","''")&"'")&"),"
-- ============================================================

USE DailyWorkReport;
SET XACT_ABORT ON;  -- THROW or any runtime error rolls back the whole transaction

BEGIN TRAN;

-- Staging table (exists only for this session)
CREATE TABLE #Src (
    WorkerNumber INT NOT NULL,
    Name NVARCHAR(100) NULL
);

INSERT INTO #Src (WorkerNumber, Name) VALUES
(1001, N'Sample worker')
-- Paste the VALUES rows generated from Excel here (replace the sample row above).
-- Do not put a comma after the last row.
;

-- Normalize: trim both ends; empty string -> NULL
UPDATE #Src SET
    Name = NULLIF(LTRIM(RTRIM(Name)), '');

-- Check 1: duplicate WorkerNumber in the Excel data -> display and abort
IF EXISTS (SELECT 1 FROM #Src GROUP BY WorkerNumber HAVING COUNT(*) > 1)
BEGIN
    SELECT WorkerNumber, COUNT(*) AS Cnt
    FROM #Src
    GROUP BY WorkerNumber
    HAVING COUNT(*) > 1;

    THROW 50001, 'Duplicate WorkerNumber found in the Excel data. Rolled back.', 1;
END;

-- Capture only the rows inserted by this script
CREATE TABLE #NewWorkers (
    Id INT NOT NULL,
    WorkerNumber INT NOT NULL,
    Name NVARCHAR(100) NULL
);

-- Insert Workers (skip WorkerNumbers that already exist)
INSERT INTO Workers (WorkerNumber, Name)
OUTPUT INSERTED.Id, INSERTED.WorkerNumber, INSERTED.Name
    INTO #NewWorkers (Id, WorkerNumber, Name)
SELECT s.WorkerNumber, s.Name
FROM #Src s
WHERE NOT EXISTS (SELECT 1 FROM Workers w WHERE w.WorkerNumber = s.WorkerNumber);

-- Check 2: Workers added by this run
SELECT Id, WorkerNumber, Name
FROM #NewWorkers
ORDER BY WorkerNumber;

-- Check 3: Excel rows skipped because the WorkerNumber already existed
SELECT s.WorkerNumber, s.Name AS ExcelName, w.Name AS ExistingName
FROM #Src s
JOIN Workers w ON w.WorkerNumber = s.WorkerNumber
WHERE NOT EXISTS (SELECT 1 FROM #NewWorkers n WHERE n.WorkerNumber = s.WorkerNumber)
ORDER BY s.WorkerNumber;

-- Run with ROLLBACK first. Change to COMMIT only after checking the results.
ROLLBACK;
