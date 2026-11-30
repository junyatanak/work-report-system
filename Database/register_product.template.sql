-- ============================================================
-- Register Products from Excel data
--
-- Usage:
--   1. Generate VALUES rows in Excel (see the formula below).
--   2. Paste them into the INSERT INTO #Src section, replacing the sample row.
--   3. Run with ROLLBACK first and check the result sets.
--   4. If everything looks right, change ROLLBACK to COMMIT and run again.
--
-- Rules:
--   - WorkClass names are NEVER created here. If any name is missing in WorkClasses,
--     the missing names are displayed and the whole script is rolled back.
--   - Rows whose ProductCode already exists are skipped (not updated).
--   - Do not put GO in this script (it must run as a single batch).
--
-- Excel formula (A=ProductCode, B=Name, C=WorkClass name):
--   ="(N'"&SUBSTITUTE(A2,"'","''")&"',N'"&SUBSTITUTE(B2,"'","''")&"',N'"&SUBSTITUTE(C2,"'","''")&"'),"
-- ============================================================

USE DailyWorkReport;
SET XACT_ABORT ON;  -- THROW or any runtime error rolls back the whole transaction

BEGIN TRAN;

-- Staging table (exists only for this session)
CREATE TABLE #Src (
    ProductCode NVARCHAR(100) NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    WorkClassName NVARCHAR(100) NOT NULL
)

INSERT INTO #Src (ProductCode, Name, WorkClassName) VALUES
(N'SAMPLE-001', N'Sample product', N'SAMPLECLASS')
-- Paste the VALUES rows generated from Excel here (replace the sample row above).
-- Do not put a comma after the last row.
;

-- Normalize: trim both ends; WorkClass names are stored in upper case
UPDATE #Src SET
    ProductCode = UPPER(LTRIM(RTRIM(ProductCode))),
    Name = LTRIM(RTRIM(Name)),
    WorkClassName = UPPER(LTRIM(RTRIM(WorkClassName)));

-- Check 1: duplicate ProductCode in the Excel data -> display and abort
IF EXISTS (SELECT 1 FROM #Src GROUP BY ProductCode HAVING COUNT(*) > 1)
BEGIN
    SELECT ProductCode, COUNT(*) AS Cnt
    FROM #Src
    GROUP BY ProductCode
    HAVING COUNT(*) > 1;

    THROW 50001, 'Duplicate ProductCode found in the Excel data. Rolled back.', 1;
END;

-- Check 2: WorkClass names that do not exist in the master -> display and abort
IF EXISTS (
    SELECT 1 FROM #Src s
    WHERE NOT EXISTS (SELECT 1 FROM WorkClasses wc WHERE wc.Name = s.WorkClassName)
)
BEGIN
    SELECT DISTINCT s.WorkClassName AS MissingWorkClassName
    FROM #Src s
    WHERE NOT EXISTS (SELECT 1 FROM WorkClasses wc WHERE wc.Name = s.WorkClassName)
    ORDER BY s.WorkClassName;

    THROW 50002, 'WorkClass name(s) not found in the master. Rolled back.', 1;
END;

-- Capture only the rows inserted by this script
CREATE TABLE #NewProducts (
    Id INT NOT NULL,
    ProductCode NVARCHAR(100) NOT NULL,
    Name NVARCHAR(100) NOT NULL,
    WorkClassId INT NOT NULL
);

-- Insert Products (skip ProductCodes that already exist)
INSERT INTO Products (ProductCode, Name, WorkClassId)
OUTPUT INSERTED.Id, INSERTED.ProductCode, INSERTED.Name, INSERTED.WorkClassId
    INTO #NewProducts (Id, ProductCode, Name, WorkClassId)
SELECT s.ProductCode, s.Name, wc.Id
FROM #Src s
JOIN WorkClasses wc ON wc.Name = s.WorkClassName
WHERE NOT EXISTS (SELECT 1 FROM Products p WHERE p.ProductCode = s.ProductCode);

-- Check 3: Products added by this run
SELECT n.Id, n.ProductCode, n.Name, wc.Name AS WorkClass
FROM #NewProducts n
JOIN WorkClasses wc ON wc.Id = n.WorkClassId
ORDER BY n.ProductCode;

-- Check 4: Excel rows skipped because the ProductCode already existed
SELECT s.ProductCode, s.Name AS ExcelName, p.Name AS ExistingName,
        s.WorkClassName AS ExcelWorkClass, wc.Name AS ExistingWorkClass
FROM #Src s
JOIN Products p ON p.ProductCode = s.ProductCode
JOIN WorkClasses wc ON wc.Id = p.WorkClassId
WHERE NOT EXISTS (SELECT 1 FROM #NewProducts n WHERE n.ProductCode = p.ProductCode)
ORDER BY s.ProductCode; 

-- Run with ROLLBACK first. Change to COMMIT only after checking the results.
ROLLBACK;