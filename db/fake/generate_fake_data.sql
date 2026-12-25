/*
    generate_fake_data.sql  (BlazorUITestDesignDb)

    Fills the made-up tables (create_fake_tables.sql first):
        Mst.WMS_LOCATION_MASTER, Inv.WMS_FILE_SOH_BARCODE, Inb.WMS_FILE_INBOUND_PO, Inb.WMS_FILE_INBOUND
    Oub.WMS_FILE_OUTBOUND and Dlv.WMS_FILE_POD stay empty.

    Nothing comes from the production copies in [Origin] except the shape of the numbers
    (measured 2026-12-25): one pallet per bin, most pallets one UID, client shares with one big
    client and a tail, each client mostly in a main chamber, expiry spread, about 5% on hold,
    94% of booking lines received exactly. Clients, products and codes are invented.
    Most clients have products in two or three temperature classes (one keeps a single class, for
    contrast), and a pallet always holds a product that matches its chamber's temperature.

    Warehouse: 8 chambers x 960 bins (2 aisles x 20 bays x 6 levels x 4 positions) = 7680 bins
        01-04 frozen, 05-06 chiller, 07 ambient (rack code CCAABBLP)
        M1    mezzanine, frozen         (code M1AABBLLPP)
        plus 2 staging lanes per chamber (in the master, outside the racks) and 4 dock doors (not in the master).
    Time: 30 daily snapshots, 2026-11-25 .. 2026-12-24. Each bin is a timeline of stays; a stay is
    one pallet. A pallet that arrives inside the range gets a booking line (PO) and GR rows; on its
    arrival day it may still sit in staging or at a dock.

    Deterministic: the same @Seed gives the same data. Safe to run again: the four tables are
    emptied and filled in one transaction.
    @DryRun = 1 builds everything in temp tables and shows the summary without writing.
*/
USE BlazorUITestDesignDb;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @DryRun bit         = 0;
DECLARE @Seed   varchar(20) = 'fake-2026';
DECLARE @Day0   date        = '2026-11-25';
DECLARE @Days   int         = 30;
DECLARE @LastDate date      = DATEADD(day, @Days - 1, @Day0);
DECLARE @Started datetime2  = SYSDATETIME();

/* ================= reference data ================= */
DROP TABLE IF EXISTS #n;
SELECT a.x + 10 * b.x + 100 * c.x + 1000 * d.x AS n
INTO #n
FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) a(x)
CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) b(x)
CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) c(x)
CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) d(x);
CREATE UNIQUE CLUSTERED INDEX IX_n ON #n (n);

DROP TABLE IF EXISTS #client;
CREATE TABLE #client (ClientNo int PRIMARY KEY, ClientId varchar(20) NOT NULL, Client nvarchar(200) NOT NULL, SkuCount int NULL);
INSERT #client (ClientNo, ClientId, Client) VALUES
    (1, 'ARP', N'Arctic Pantry Foods'),
    (2, 'BFH', N'Bluefin Harbor Seafood'),
    (3, 'PSC', N'Polar Scoop Ice Cream'),
    (4, 'VLD', N'Valley Dairy'),
    (5, 'GCB', N'Golden Crust Bakery'),
    (6, 'LFP', N'Leafy Fields Produce'),
    (7, 'DGD', N'Dry Goods Depot'),
    (8, 'MBC', N'Morning Bean Coffee'),
    (9, 'TBS', N'Tiny Bites Snacks');

DROP TABLE IF EXISTS #sku;
CREATE TABLE #sku (
    SkuNo int PRIMARY KEY, ClientNo int NOT NULL, Idx int NOT NULL, ProductCode varchar(30) NOT NULL,
    [Description] nvarchar(200) NOT NULL, Category nvarchar(100) NOT NULL, SubCategory nvarchar(100) NOT NULL,
    UOM varchar(10) NOT NULL, KgPerUnit decimal(9, 3) NOT NULL, UnitsPerPallet int NOT NULL,
    M3PerUnit decimal(9, 4) NOT NULL, Serial bit NOT NULL);
INSERT #sku VALUES
    ( 1, 1, 0, 'ARP-BEEF-10',  N'Beef cuts 10 kg',              N'Frozen',  N'Meat',      'CAR',  10.0,  60, 0.0200, 1),
    ( 2, 1, 1, 'ARP-CHKN-12',  N'Chicken wings 12 kg',          N'Frozen',  N'Meat',      'CAR',  12.0,  50, 0.0240, 0),
    ( 3, 2, 0, 'BFH-SHRP-05',  N'Shrimp 5 kg',                  N'Frozen',  N'Seafood',   'CAR',   5.0,  80, 0.0120, 0),
    ( 4, 2, 1, 'BFH-TUNA-20',  N'Tuna loin 20 kg',              N'Frozen',  N'Seafood',   'CAR',  20.0,  30, 0.0350, 1),
    ( 5, 3, 0, 'PSC-VAN-4L',   N'Vanilla ice cream 4 x 4 L',    N'Frozen',  N'Ice cream', 'CASE',  9.0,  60, 0.0220, 0),
    ( 6, 3, 1, 'PSC-CHO-4L',   N'Chocolate ice cream 4 x 4 L',  N'Frozen',  N'Ice cream', 'CASE',  9.0,  60, 0.0220, 0),
    ( 7, 4, 0, 'VLD-MILK-12',  N'Fresh milk 12 x 1 L',          N'Chiller', N'Dairy',     'CASE', 12.5,  60, 0.0150, 0),
    ( 8, 4, 1, 'VLD-YOG-24',   N'Yogurt cups 24 x 150 g',       N'Chiller', N'Dairy',     'CASE',  3.8, 120, 0.0080, 0),
    ( 9, 5, 0, 'GCB-CROI-60',  N'Croissant dough 60 pcs',       N'Frozen',  N'Bakery',    'BOX',   4.5,  80, 0.0200, 0),
    (10, 6, 0, 'LFP-LETT-05',  N'Lettuce 5 kg crate',           N'Chiller', N'Produce',   'KRJ',   5.0,  40, 0.0400, 0),
    (11, 6, 1, 'LFP-TOMA-10',  N'Tomatoes 10 kg crate',         N'Chiller', N'Produce',   'KRJ',  10.0,  40, 0.0400, 0),
    (12, 7, 0, 'DGD-RICE-25',  N'Rice 25 kg',                   N'Ambient', N'Dry goods', 'BAG',  25.0,  32, 0.0350, 0),
    (13, 7, 1, 'DGD-FLOUR-25', N'Wheat flour 25 kg',            N'Ambient', N'Dry goods', 'BAG',  25.0,  32, 0.0350, 0),
    (14, 8, 0, 'MBC-BEAN-01',  N'Coffee beans 1 kg',            N'Ambient', N'Beverage',  'PAC',   1.0, 300, 0.0030, 0),
    (15, 9, 0, 'TBS-NUGG-01',  N'Chicken nuggets 1 kg',         N'Frozen',  N'Snacks',    'PAC',   1.0,  60, 0.0030, 0),
    -- a second temperature class for most clients (DGD stays ambient only)
    (16, 1, 2, 'ARP-SAUS-06',  N'Chilled sausages 6 kg',        N'Chiller', N'Meat',      'CAR',   6.0,  80, 0.0120, 0),
    (17, 2, 2, 'BFH-SALM-10',  N'Fresh salmon fillet 10 kg',    N'Chiller', N'Seafood',   'CAR',  10.0,  50, 0.0200, 0),
    (18, 4, 2, 'VLD-UHT-12',   N'UHT milk 12 x 1 L',            N'Ambient', N'Dairy',     'CASE', 12.5,  60, 0.0150, 0),
    (19, 5, 1, 'GCB-RUSK-10',  N'Rusk biscuits 10 kg',          N'Ambient', N'Bakery',    'BOX',  10.0,  60, 0.0300, 0),
    (20, 6, 2, 'LFP-PEAS-10',  N'Frozen peas 10 kg',            N'Frozen',  N'Produce',   'CAR',  10.0,  60, 0.0180, 0),
    (21, 8, 1, 'MBC-CBRW-12',  N'Cold brew coffee 12 x 250 ml', N'Chiller', N'Beverage',  'CASE',  3.5, 150, 0.0050, 0),
    (22, 9, 1, 'TBS-CHIP-01',  N'Potato chips 1 kg',            N'Ambient', N'Snacks',    'PAC',   1.0, 200, 0.0040, 0);
UPDATE c SET SkuCount = (SELECT COUNT(*) FROM #sku k WHERE k.ClientNo = c.ClientNo) FROM #client c;

-- Occupancy = share of time a bin holds a pallet; StayMin/Max = days a pallet stays.
DROP TABLE IF EXISTS #chamber;
CREATE TABLE #chamber (Chamber varchar(2) PRIMARY KEY, Kind varchar(10) NOT NULL, Env varchar(10) NOT NULL,
                       Occupancy decimal(4, 2) NOT NULL, StayMin int NOT NULL, StayMax int NOT NULL);
INSERT #chamber VALUES
    ('01', 'RACK',      'Frozen',  0.95, 20, 60),
    ('02', 'RACK',      'Frozen',  0.92, 20, 60),
    ('03', 'RACK',      'Frozen',  0.88, 20, 60),
    ('04', 'RACK',      'Frozen',  0.80, 20, 60),
    ('05', 'RACK',      'Chiller', 0.75,  5, 20),
    ('06', 'RACK',      'Chiller', 0.65,  5, 20),
    ('07', 'RACK',      'Ambient', 0.85, 15, 45),
    ('M1', 'MEZZANINE', 'Frozen',  0.45, 10, 40);

-- Which clients a chamber holds, and how much (weights; turned into ranges 0..1 below).
-- Each client gets at least one of the 8 blocks of every chamber it is listed in
-- (04-07 and M1 use block counts as weights).
DROP TABLE IF EXISTS #cc;
CREATE TABLE #cc (Chamber varchar(2) NOT NULL, ClientNo int NOT NULL, W decimal(9, 4) NOT NULL, Lo decimal(9, 6) NULL, Hi decimal(9, 6) NULL);
INSERT #cc (Chamber, ClientNo, W) VALUES
    ('01', 1, 70), ('01', 5, 20), ('01', 3, 10),
    ('02', 1, 55), ('02', 2, 35), ('02', 5, 10),
    ('03', 2, 50), ('03', 1, 25), ('03', 3, 25),
    ('04', 3, 3), ('04', 5, 2), ('04', 6, 2), ('04', 2, 1),
    ('05', 4, 4), ('05', 1, 2), ('05', 6, 1), ('05', 2, 1),
    ('06', 6, 4), ('06', 4, 2), ('06', 8, 1), ('06', 1, 1),
    ('07', 7, 3), ('07', 8, 2), ('07', 4, 1), ('07', 5, 1), ('07', 9, 1),
    ('M1', 9, 5), ('M1', 5, 2), ('M1', 3, 1);
WITH r AS (
    SELECT Chamber, ClientNo,
           CAST(SUM(W) OVER (PARTITION BY Chamber ORDER BY W DESC, ClientNo ROWS UNBOUNDED PRECEDING)
                / SUM(W) OVER (PARTITION BY Chamber) AS decimal(9, 6)) AS Hi
    FROM #cc)
UPDATE cc SET Hi = r.Hi FROM #cc cc JOIN r ON r.Chamber = cc.Chamber AND r.ClientNo = cc.ClientNo;
WITH r AS (SELECT Chamber, ClientNo, LAG(Hi, 1, 0) OVER (PARTITION BY Chamber ORDER BY Hi) AS Lo FROM #cc)
UPDATE cc SET Lo = r.Lo FROM #cc cc JOIN r ON r.Chamber = cc.Chamber AND r.ClientNo = cc.ClientNo;

-- Products a client can put in a chamber of each temperature: those of the same category (the
-- mezzanine counts as frozen); a client with none in that class falls back to all its products.
DROP TABLE IF EXISTS #skuenv;
SELECT e.Env, k.ClientNo, k.SkuNo,
       ROW_NUMBER() OVER (PARTITION BY e.Env, k.ClientNo ORDER BY k.Idx) - 1 AS EIdx,
       COUNT(*) OVER (PARTITION BY e.Env, k.ClientNo) AS ECnt
INTO #skuenv
FROM (SELECT DISTINCT Env FROM #chamber) e
JOIN #sku k ON k.Category = e.Env
            OR NOT EXISTS (SELECT 1 FROM #sku m WHERE m.ClientNo = k.ClientNo AND m.Category = e.Env);

/* ================= bins ================= */
DROP TABLE IF EXISTS #bin;
SELECT ROW_NUMBER() OVER (ORDER BY c.Chamber, a.n, b.n, l.n, p.n) AS BinId,
       c.Chamber, c.Kind, c.Env, a.n AS Aisle, b.n AS Bay, l.n AS Lvl, p.n AS Pos,
       (a.n - 1) * 4 + (b.n - 1) / 5 AS Block,   -- 8 blocks of 5 bays per chamber: a client fills whole blocks
       CAST(CASE c.Kind
                WHEN 'RACK' THEN CONCAT(c.Chamber, RIGHT(CONCAT('0', a.n), 2), RIGHT(CONCAT('0', b.n), 2), l.n, p.n)
                ELSE CONCAT(c.Chamber, RIGHT(CONCAT('0', a.n), 2), RIGHT(CONCAT('0', b.n), 2), RIGHT(CONCAT('0', l.n), 2), RIGHT(CONCAT('0', p.n), 2))
            END AS varchar(20)) AS Loc
INTO #bin
FROM #chamber c
CROSS JOIN (SELECT n FROM #n WHERE n BETWEEN 1 AND 2)  a
CROSS JOIN (SELECT n FROM #n WHERE n BETWEEN 1 AND 20) b
CROSS JOIN (SELECT n FROM #n WHERE n BETWEEN 1 AND 6)  l
CROSS JOIN (SELECT n FROM #n WHERE n BETWEEN 1 AND 4)  p;
CREATE UNIQUE CLUSTERED INDEX IX_bin ON #bin (BinId);

-- Each block gets one main client: the 8 blocks of a chamber are shared out by the chamber's
-- weights (block midpoint against the 0..1 ranges), so a client fills neighbouring blocks.
DROP TABLE IF EXISTS #block;
SELECT b.Chamber, b.Block, cc.ClientNo
INTO #block
FROM (SELECT DISTINCT Chamber, Block FROM #bin) b
JOIN #cc cc ON cc.Chamber = b.Chamber AND (b.Block + 0.5) / 8.0 >= cc.Lo AND (b.Block + 0.5) / 8.0 < cc.Hi;

/* ================= stays (one stay = one pallet) ================= */
-- Up to 16 stays per bin: stay length L, then an empty gap G sized so the bin is busy about Occupancy of the time.
DROP TABLE IF EXISTS #seg;
SELECT b.BinId, s.n AS SegNo, x.L, x.G
INTO #seg
FROM #bin b
JOIN #chamber c ON c.Chamber = b.Chamber
CROSS JOIN (SELECT n FROM #n WHERE n < 16) s
CROSS APPLY (SELECT HASHBYTES('MD5', CONCAT(@Seed, '|seg|', b.BinId, '|', s.n)) AS h) hx
CROSS APPLY (SELECT
    c.StayMin + ABS(CAST(SUBSTRING(hx.h, 1, 4) AS int) % (c.StayMax - c.StayMin + 1)) AS L,
    CAST(FLOOR(ABS(CAST(SUBSTRING(hx.h, 5, 4) AS int) % 1000000) / 1000000.0
               * 2.0 * ((c.StayMin + c.StayMax) / 2.0) * (1 - c.Occupancy) / c.Occupancy) AS int) AS G) x;

-- The first stay starts somewhere before day 0, so day 0 already looks like a working warehouse.
DROP TABLE IF EXISTS #t0;
SELECT BinId, -ABS(CAST(SUBSTRING(HASHBYTES('MD5', CONCAT(@Seed, '|t0|', BinId)), 1, 4) AS int) % (L + G)) AS T0
INTO #t0
FROM #seg WHERE SegNo = 0;

DROP TABLE IF EXISTS #pal0;
SELECT ROW_NUMBER() OVER (ORDER BY x.BinId, x.SegNo) AS PalNo, x.BinId, x.Start, x.Start + x.L AS Stop
INTO #pal0
FROM (
    SELECT s.BinId, s.SegNo, s.L,
           t.T0 + SUM(s.L + s.G) OVER (PARTITION BY s.BinId ORDER BY s.SegNo ROWS UNBOUNDED PRECEDING) - (s.L + s.G) AS Start
    FROM #seg s JOIN #t0 t ON t.BinId = s.BinId
) x
WHERE x.Start < @Days AND x.Start + x.L > 0;   -- present on at least one snapshot day (Start <= day < Stop)

/* ================= pallets ================= */
DROP TABLE IF EXISTS #pal;
SELECT p.PalNo,
       CAST(CONCAT('P', RIGHT(CONCAT('000000', p.PalNo), 7)) AS varchar(30)) AS PalletID,
       p.BinId, b.Loc, b.Chamber, b.Kind, b.Env, p.Start, p.Stop,
       DATEADD(day, p.Start, @Day0) AS ArrDate,
       cl.ClientNo, k.SkuNo, k.Serial, k.UnitsPerPallet, k.KgPerUnit, k.M3PerUnit,
       q.Qty,
       CASE WHEN k.Serial = 1 THEN 3 + CAST(FLOOR(r.r12 * 4) AS int) ELSE 1 END AS Uids,
       CASE WHEN r.r6 < 0.05 THEN 1 ELSE 0 END AS Hold,
       an.Anomaly,
       CAST(q.Qty * k.KgPerUnit AS decimal(18, 2)) AS NetWtTrue,
       CAST(CASE an.Anomaly WHEN 'ZERO' THEN 0 WHEN 'OFF' THEN q.Qty * k.KgPerUnit * 1.4 ELSE q.Qty * k.KgPerUnit END AS decimal(18, 2)) AS NetWt,
       DATEADD(day, e2.ExpDays, @LastDate) AS [Exp],
       CASE WHEN r.r10 < 0.3
            THEN DATEADD(day, -CASE k.Category WHEN N'Frozen' THEN 540 WHEN N'Chiller' THEN 30 ELSE 720 END, DATEADD(day, e2.ExpDays, @LastDate)) END AS Mfg,
       CASE WHEN p.Start >= 0 THEN CASE WHEN r.r11 < 0.5 THEN 'STAGING' WHEN r.r11 < 0.6 THEN 'DOCK' ELSE 'BIN' END ELSE 'BIN' END AS Arrival,
       CAST(CONCAT('STG-', b.Chamber, '-', 1 + CAST(FLOOR(r.r11 * 1000) AS int) % 2) AS varchar(20)) AS StagingLoc,
       CAST(CONCAT('DOCK-', 1 + CAST(FLOOR(r.r11 * 10000) AS int) % 4) AS varchar(20)) AS DockLoc
INTO #pal
FROM #pal0 p
JOIN #bin b ON b.BinId = p.BinId
JOIN #block bl ON bl.Chamber = b.Chamber AND bl.Block = b.Block
CROSS APPLY (SELECT HASHBYTES('MD5', CONCAT(@Seed, '|palA|', p.PalNo)) AS h1,
                    HASHBYTES('MD5', CONCAT(@Seed, '|palB|', p.PalNo)) AS h2,
                    HASHBYTES('MD5', CONCAT(@Seed, '|palC|', p.PalNo)) AS h3) hx
CROSS APPLY (SELECT
    ABS(CAST(SUBSTRING(hx.h1,  1, 4) AS int) % 1000000) / 1000000.0 AS r1,
    ABS(CAST(SUBSTRING(hx.h1,  5, 4) AS int) % 1000000) / 1000000.0 AS r2,
    ABS(CAST(SUBSTRING(hx.h1,  9, 4) AS int) % 1000000) / 1000000.0 AS r3,
    ABS(CAST(SUBSTRING(hx.h1, 13, 4) AS int) % 1000000) / 1000000.0 AS r4,
    ABS(CAST(SUBSTRING(hx.h2,  1, 4) AS int) % 1000000) / 1000000.0 AS r5,
    ABS(CAST(SUBSTRING(hx.h2,  5, 4) AS int) % 1000000) / 1000000.0 AS r6,
    ABS(CAST(SUBSTRING(hx.h2,  9, 4) AS int) % 1000000) / 1000000.0 AS r7,
    ABS(CAST(SUBSTRING(hx.h2, 13, 4) AS int) % 1000000) / 1000000.0 AS r8,
    ABS(CAST(SUBSTRING(hx.h3,  1, 4) AS int) % 1000000) / 1000000.0 AS r9,
    ABS(CAST(SUBSTRING(hx.h3,  5, 4) AS int) % 1000000) / 1000000.0 AS r10,
    ABS(CAST(SUBSTRING(hx.h3,  9, 4) AS int) % 1000000) / 1000000.0 AS r11,
    ABS(CAST(SUBSTRING(hx.h3, 13, 4) AS int) % 1000000) / 1000000.0 AS r12) r
-- 90% the block's client, otherwise any client of the chamber.
OUTER APPLY (SELECT TOP (1) cc.ClientNo FROM #cc cc WHERE cc.Chamber = b.Chamber AND r.r2 >= cc.Lo AND r.r2 < cc.Hi) alt
CROSS APPLY (SELECT CASE WHEN r.r1 < 0.9 THEN bl.ClientNo ELSE alt.ClientNo END AS ClientNo) pick
JOIN #client cl ON cl.ClientNo = pick.ClientNo
-- one of the client's products that matches the chamber's temperature
JOIN #skuenv se ON se.Env = b.Env AND se.ClientNo = cl.ClientNo AND se.EIdx = CAST(FLOOR(r.r3 * se.ECnt) AS int)
JOIN #sku k ON k.SkuNo = se.SkuNo
-- 80% full pallets, 20% partial (30-90%).
CROSS APPLY (SELECT CASE WHEN r.r4 >= 0.2 THEN k.UnitsPerPallet ELSE CEILING(k.UnitsPerPallet * (0.3 + 0.6 * r.r5)) END AS Qty) q
CROSS APPLY (SELECT CASE
    WHEN k.Serial = 1 AND r.r7 < 0.03 THEN 'MISMATCH'   -- serial weights 15% above the pallet weight
    WHEN k.Serial = 0 AND r.r7 < 0.01 THEN 'ZERO'       -- pallet weight missing
    WHEN k.Serial = 0 AND r.r7 < 0.03 THEN 'OFF'        -- pallet weight 40% too high
    ELSE 'OK' END AS Anomaly) an
-- Days from the last snapshot to expiry, by temperature class (frozen follows the measured spread).
CROSS APPLY (SELECT CASE k.Category
    WHEN N'Frozen' THEN CASE
        WHEN r.r8 < 0.016 THEN -(1 + CAST(FLOOR(r.r9 * 60) AS int))
        WHEN r.r8 < 0.061 THEN CAST(FLOOR(r.r9 * 31) AS int)
        WHEN r.r8 < 0.217 THEN 31 + CAST(FLOOR(r.r9 * 60) AS int)
        WHEN r.r8 < 0.685 THEN 91 + CAST(FLOOR(r.r9 * 275) AS int)
        ELSE 366 + CAST(FLOOR(r.r9 * 355) AS int) END
    WHEN N'Chiller' THEN CASE
        WHEN r.r8 < 0.03 THEN -(1 + CAST(FLOOR(r.r9 * 5) AS int))
        WHEN r.r8 < 0.75 THEN CAST(FLOOR(r.r9 * 31) AS int)
        ELSE 31 + CAST(FLOOR(r.r9 * 30) AS int) END
    ELSE 60 + CAST(FLOOR(r.r9 * 640) AS int) END AS ExpDays) e
-- A pallet received inside the range expires at least 7 days after it arrived.
CROSS APPLY (SELECT CASE WHEN p.Start >= 0 AND e.ExpDays < p.Start - (@Days - 1) + 7
                         THEN p.Start - (@Days - 1) + 7 + CAST(FLOOR(r.r9 * 30) AS int)
                         ELSE e.ExpDays END AS ExpDays) e2;
CREATE UNIQUE CLUSTERED INDEX IX_pal ON #pal (PalNo);

/* ================= location master ================= */
DROP TABLE IF EXISTS #master;
SELECT Loc AS wlm_location, Kind AS wlm_area_type, 'WH01' AS wlm_warehouse_id, Chamber AS wlm_parent,
       CASE Kind WHEN 'MEZZANINE' THEN 'Mezzanine' ELSE 'Rack' END AS wlm_product_category,
       Env AS wlm_storage_environment,
       CAST(CASE Kind WHEN 'MEZZANINE' THEN 300 ELSE 1000 END AS decimal(18, 3)) AS wlm_weight_value,
       CAST(CASE Kind WHEN 'MEZZANINE' THEN 0.5 ELSE 1.8 END AS decimal(18, 3)) AS wlm_volume_value,
       CAST(1 AS bit) AS wlm_location_status, BinId AS wlm_sequence_number,
       CASE Kind WHEN 'MEZZANINE' THEN 'SHELF' ELSE 'PALLET' END AS wlm_location_type
INTO #master
FROM #bin
UNION ALL
SELECT CAST(CONCAT('STG-', c.Chamber, '-', s.n) AS varchar(20)), 'STAGING', 'WH01', c.Chamber, 'Staging', c.Env,
       CAST(5000 AS decimal(18, 3)), CAST(20 AS decimal(18, 3)), CAST(1 AS bit), 100000 + ROW_NUMBER() OVER (ORDER BY c.Chamber, s.n), 'LANE'
FROM #chamber c CROSS JOIN (SELECT n FROM #n WHERE n BETWEEN 1 AND 2) s;

/* ================= SOH: one row per UID per day the pallet is in the warehouse ================= */
DROP TABLE IF EXISTS #soh;
SELECT DATEADD(day, d.n, @Day0) AS [Date],
       CONVERT(char(6), DATEADD(day, d.n, @Day0), 112) AS Period,
       cl.ClientId, cl.Client,
       loc.Location, loc.LocationArea,
       p.PalletID, k.ProductCode, k.[Description], k.Category AS ProductCategory, k.SubCategory AS ProductSubCategory,
       CAST(CONCAT('B', CONVERT(char(4), p.ArrDate, 12)) AS varchar(30)) AS Batch,
       p.Mfg, p.[Exp],
       CAST(CONCAT(p.PalletID, '-', RIGHT(CONCAT('0', u.n + 1), 2)) AS varchar(40)) AS SerialNo,
       uq.Qty AS TotalQty, k.UOM,
       CAST(uq.Qty - CASE WHEN p.Hold = 1 THEN uq.Qty ELSE 0 END - al.Allocated AS decimal(18, 2)) AS AvailableQty,
       al.Allocated AS AllocatedQty,
       p.NetWt,
       CAST(CASE WHEN p.NetWt = 0 THEN 0 ELSE p.NetWt * 1.05 + 20 END AS decimal(18, 2)) AS GrossWt,
       CAST(uq.Qty * k.M3PerUnit AS decimal(18, 3)) AS Volume,
       CASE WHEN p.Hold = 1 THEN 'HOLD' ELSE 'GOOD' END AS InventoryCategory,
       sw.SerialWeight,
       CAST(CASE WHEN p.Hold = 1 THEN uq.Qty ELSE 0 END AS decimal(18, 2)) AS HoldQty,
       CASE WHEN p.Hold = 1 THEN 'TRUE' ELSE 'FALSE' END AS OnHold
INTO #soh
FROM #pal p
JOIN #client cl ON cl.ClientNo = p.ClientNo
JOIN #sku k ON k.SkuNo = p.SkuNo
JOIN #n d ON d.n >= CASE WHEN p.Start < 0 THEN 0 ELSE p.Start END
         AND d.n <  CASE WHEN p.Stop > @Days THEN @Days ELSE p.Stop END
JOIN #n u ON u.n < p.Uids
CROSS APPLY (SELECT
    CAST(CASE WHEN d.n = p.Start AND p.Arrival = 'STAGING' THEN p.StagingLoc
              WHEN d.n = p.Start AND p.Arrival = 'DOCK'    THEN p.DockLoc
              ELSE p.Loc END AS varchar(20)) AS Location,
    CAST(CASE WHEN d.n = p.Start AND p.Arrival = 'STAGING' THEN 'STAGING'
              WHEN d.n = p.Start AND p.Arrival = 'DOCK'    THEN 'DOCK'
              ELSE UPPER(p.Env) END AS varchar(20)) AS LocationArea) loc
-- Quantity split over the UIDs; the last UID takes the rounding rest.
CROSS APPLY (SELECT CAST(CASE WHEN u.n < p.Uids - 1 THEN ROUND(1.0 * p.Qty / p.Uids, 2)
                              ELSE p.Qty - ROUND(1.0 * p.Qty / p.Uids, 2) * (p.Uids - 1) END AS decimal(18, 2)) AS Qty) uq
-- Allocated on its last day when it leaves before the range ends (and is not on hold).
CROSS APPLY (SELECT CAST(CASE WHEN d.n = p.Stop - 1 AND p.Stop < @Days AND p.Hold = 0 THEN uq.Qty ELSE 0 END AS decimal(18, 2)) AS Allocated) al
-- Serial weight only for serial-tracked products; the same UID weighs the same every day.
CROSS APPLY (SELECT CAST(CASE WHEN p.Serial = 1 THEN
                 p.NetWtTrue / p.Uids
                 * (0.98 + 0.04 * ABS(CAST(SUBSTRING(HASHBYTES('MD5', CONCAT(@Seed, '|uid|', p.PalNo, '|', u.n)), 1, 4) AS int) % 1000000) / 1000000.0)
                 * CASE WHEN p.Anomaly = 'MISMATCH' THEN 1.15 ELSE 1 END
             END AS decimal(18, 2)) AS SerialWeight) sw;

/* ================= bookings, PO lines and GR rows for pallets received inside the range ================= */
-- A client's trucks of one day: the 4 biggest clients split the day over 2 mixed bookings,
-- the other clients book each product on its own (one booking a day for a one-product client).
DROP TABLE IF EXISTS #palgr;
SELECT p.*, x.BookingSeq,
       CAST(CONCAT('BK', CONVERT(char(6), p.ArrDate, 12), '-', RIGHT(CONCAT('0', p.ClientNo), 2), '-', x.BookingSeq) AS varchar(30)) AS BookingNumber
INTO #palgr
FROM #pal p
JOIN #sku k ON k.SkuNo = p.SkuNo
CROSS APPLY (SELECT CASE WHEN p.ClientNo <= 4 THEN 1 + p.PalNo % 2 ELSE 1 + k.Idx END AS BookingSeq) x
WHERE p.Start BETWEEN 0 AND @Days - 1;

DROP TABLE IF EXISTS #booking;
SELECT b.BookingNumber, b.ClientNo, b.ArrDate,
       CAST(REPLACE(b.BookingNumber, 'BK', 'JB') AS varchar(30)) AS JobNumber,
       CAST(CASE WHEN r.rb1 < 0.10 THEN 'InboundReturns' ELSE 'Inbound' END AS varchar(20)) AS InboundType,
       CASE WHEN r.rb2 < 0.30 THEN DATEADD(day, -1, b.ArrDate) ELSE b.ArrDate END AS BookingDate,
       360 + CAST(FLOOR(r.rb3 * 840) AS int) AS ScanMinute,      -- first scan between 06:00 and 20:00
       30 + CAST(FLOOR(r.rb4 * 150) AS int) AS GrnDelayMinutes,
       1 + CAST(FLOOR(r.rb5 * 3) AS int) AS CreatedDaysBefore,
       10000 + CAST(FLOOR(r.rb6 * 89999) AS int) AS PoNumber,
       r.rb7 AS NotReceivedDraw
INTO #booking
FROM (SELECT DISTINCT BookingNumber, ClientNo, ArrDate FROM #palgr) b
CROSS APPLY (SELECT HASHBYTES('MD5', CONCAT(@Seed, '|bk|', b.BookingNumber)) AS h,
                    HASHBYTES('MD5', CONCAT(@Seed, '|bk2|', b.BookingNumber)) AS h2) hx
CROSS APPLY (SELECT
    ABS(CAST(SUBSTRING(hx.h,   1, 4) AS int) % 1000000) / 1000000.0 AS rb1,
    ABS(CAST(SUBSTRING(hx.h,   5, 4) AS int) % 1000000) / 1000000.0 AS rb2,
    ABS(CAST(SUBSTRING(hx.h,   9, 4) AS int) % 1000000) / 1000000.0 AS rb3,
    ABS(CAST(SUBSTRING(hx.h,  13, 4) AS int) % 1000000) / 1000000.0 AS rb4,
    ABS(CAST(SUBSTRING(hx.h2,  1, 4) AS int) % 1000000) / 1000000.0 AS rb5,
    ABS(CAST(SUBSTRING(hx.h2,  5, 4) AS int) % 1000000) / 1000000.0 AS rb6,
    ABS(CAST(SUBSTRING(hx.h2,  9, 4) AS int) % 1000000) / 1000000.0 AS rb7) r;

-- Received lines: the booking asked for POQty; the GR shows what arrived (Q).
--   94% exact, 4% short (the difference is the reject), 0.5% over, rest exact.
DROP TABLE IF EXISTS #poline;
SELECT g.BookingNumber, g.SkuNo, g.Q, g.Pallets, g.MinExp,
       CAST(CASE WHEN r.rl1 < 0.94  THEN g.Q
                 WHEN r.rl1 < 0.98  THEN CEILING(g.Q / (1 - (0.05 + 0.15 * r.rl2)))
                 WHEN r.rl1 < 0.985 THEN CASE WHEN FLOOR(g.Q * 0.95) < 1 THEN 1 ELSE FLOOR(g.Q * 0.95) END
                 ELSE g.Q END AS decimal(19, 5)) AS POQty,
       CAST(CASE WHEN r.rl1 < 0.94 THEN 'EXACT' WHEN r.rl1 < 0.98 THEN 'SHORT' WHEN r.rl1 < 0.985 THEN 'OVER' ELSE 'EXACT' END AS varchar(20)) AS LineKind,
       CAST('Completed' AS varchar(20)) AS JobStatus
INTO #poline
FROM (SELECT BookingNumber, SkuNo, SUM(Qty) AS Q, COUNT(*) AS Pallets, MIN([Exp]) AS MinExp FROM #palgr GROUP BY BookingNumber, SkuNo) g
CROSS APPLY (SELECT HASHBYTES('MD5', CONCAT(@Seed, '|line|', g.BookingNumber, '|', g.SkuNo)) AS h) hx
CROSS APPLY (SELECT ABS(CAST(SUBSTRING(hx.h, 1, 4) AS int) % 1000000) / 1000000.0 AS rl1,
                    ABS(CAST(SUBSTRING(hx.h, 5, 4) AS int) % 1000000) / 1000000.0 AS rl2) r;

-- Not received: some bookings also asked for another product of the client, which never came
-- (about 1.5% of all lines, as in the production copy).
-- At most one such product per booking: the first one the booking did not receive.
INSERT #poline (BookingNumber, SkuNo, Q, Pallets, MinExp, POQty, LineKind, JobStatus)
SELECT bk.BookingNumber, k.SkuNo, 0, 0, NULL, k.UnitsPerPallet * 2, 'NOT_RECEIVED', 'Completed'
FROM #booking bk
CROSS APPLY (SELECT TOP (1) m.SkuNo, m.UnitsPerPallet FROM #sku m
             WHERE m.ClientNo = bk.ClientNo
               AND NOT EXISTS (SELECT 1 FROM #poline pl WHERE pl.BookingNumber = bk.BookingNumber AND pl.SkuNo = m.SkuNo)
             ORDER BY m.Idx) k
WHERE bk.NotReceivedDraw < 0.04;

-- Not yet received: bookings for the last day whose truck has not been scanned (PO only, job still open).
INSERT #booking (BookingNumber, ClientNo, ArrDate, JobNumber, InboundType, BookingDate, ScanMinute, GrnDelayMinutes, CreatedDaysBefore, PoNumber, NotReceivedDraw)
SELECT CAST(CONCAT('BK', CONVERT(char(6), @LastDate, 12), '-', RIGHT(CONCAT('0', c.ClientNo), 2), '-9') AS varchar(30)),
       c.ClientNo, @LastDate,
       CAST(CONCAT('JB', CONVERT(char(6), @LastDate, 12), '-', RIGHT(CONCAT('0', c.ClientNo), 2), '-9') AS varchar(30)),
       'Inbound', @LastDate, 0, 0, 1, 20000 + c.ClientNo, 1
FROM #client c
WHERE ABS(CAST(SUBSTRING(HASHBYTES('MD5', CONCAT(@Seed, '|open|', c.ClientNo)), 1, 4) AS int) % 1000000) / 1000000.0 < 0.6;

INSERT #poline (BookingNumber, SkuNo, Q, Pallets, MinExp, POQty, LineKind, JobStatus)
SELECT bk.BookingNumber, k.SkuNo, 0, 0, NULL,
       k.UnitsPerPallet * (2 + ABS(CAST(SUBSTRING(HASHBYTES('MD5', CONCAT(@Seed, '|openqty|', bk.ClientNo)), 1, 4) AS int) % 8)),
       'PENDING', 'Open'
FROM #booking bk
JOIN #sku k ON k.ClientNo = bk.ClientNo AND k.Idx = 0
WHERE bk.BookingNumber LIKE '%-9';

DROP TABLE IF EXISTS #po;
SELECT cl.ClientId AS ClientCode, bk.InboundType, bk.JobNumber,
       CAST(CASE WHEN bk.InboundType = 'InboundReturns' THEN REPLACE(bk.JobNumber, 'JB', 'OB') END AS varchar(30)) AS OutboundJobNumber,
       CAST(CONCAT('PO-', cl.ClientId, '-', bk.PoNumber) AS varchar(50)) AS ConsigneeReference,
       bk.BookingNumber, 'Confirmed' AS BookingStatus, pl.JobStatus,
       CAST(DATEADD(day, -bk.CreatedDaysBefore, CAST(bk.BookingDate AS datetime2(0))) AS datetime2(0)) AS BookingCreationDate,
       CAST(bk.BookingDate AS datetime2(0)) AS BookingDate,
       k.ProductCode, CAST(CONCAT(cl.ClientId, '-', RIGHT(CONCAT('00', k.SkuNo), 3)) AS varchar(30)) AS CustomerProductCode,
       k.Category AS ProductCategory, k.SubCategory AS ProductSubCategory, k.[Description] AS ProductDescription,
       CAST(NULL AS varchar(40)) AS SerialNumber,
       pl.MinExp AS ExpiryDate,
       pl.POQty AS QuantityValue,
       CAST(pl.POQty * k.KgPerUnit AS decimal(19, 5)) AS [Weight],
       k.UOM,
       CAST(pl.POQty * k.KgPerUnit * 1.05 AS decimal(19, 5)) AS GrossWeightValue,
       CAST(CEILING(pl.POQty / k.UnitsPerPallet) AS decimal(19, 5)) AS TotalPackages,
       CAST(pl.POQty * k.KgPerUnit * 1.05 + 20 * CEILING(pl.POQty / k.UnitsPerPallet) AS decimal(19, 5)) AS TotalGrossWeight,
       CAST(DATEADD(hour, 1, CAST(bk.BookingDate AS datetime2(0))) AS datetime2(0)) AS SyncDate,
       pl.LineKind, pl.Q
INTO #po
FROM #poline pl
JOIN #booking bk ON bk.BookingNumber = pl.BookingNumber
JOIN #client cl ON cl.ClientNo = bk.ClientNo
JOIN #sku k ON k.SkuNo = pl.SkuNo;

DROP TABLE IF EXISTS #gr;
SELECT g.BookingNumber,
       CAST(DATEADD(minute, bk.ScanMinute + g.PalNo % 45, CAST(g.ArrDate AS datetime2(0))) AS datetime2(0)) AS ScanDate,
       CAST(bk.BookingDate AS date) AS BookingDate,
       cl.ClientId AS CustomerCode, bk.JobNumber,
       k.Category AS ProductCategory, k.SubCategory AS ProductSubCategory, k.ProductCode,
       CAST(CONCAT(cl.ClientId, '-', RIGHT(CONCAT('00', k.SkuNo), 3)) AS varchar(30)) AS CustomerProductCode,
       g.PalletID AS PackageId, g.Loc AS SuggestedLocation, g.Loc AS ToLocation,
       g.[Exp] AS ExpiryDate,
       CAST((g.NetWtTrue * 1.05 + 20) / g.Uids AS decimal(18, 2)) AS GrossWeight,
       CAST(CONCAT(g.PalletID, '-', RIGHT(CONCAT('0', u.n + 1), 2)) AS varchar(40)) AS SerialNo,
       CAST(CASE WHEN u.n < g.Uids - 1 THEN ROUND(1.0 * g.Qty / g.Uids, 2)
                 ELSE g.Qty - ROUND(1.0 * g.Qty / g.Uids, 2) * (g.Uids - 1) END AS decimal(18, 2)) AS Quantity,
       CAST(DATEADD(minute, bk.ScanMinute + g.PalNo % 45 + bk.GrnDelayMinutes, CAST(g.ArrDate AS datetime2(0))) AS datetime2(0)) AS GrnDate
INTO #gr
FROM #palgr g
JOIN #booking bk ON bk.BookingNumber = g.BookingNumber
JOIN #client cl ON cl.ClientNo = g.ClientNo
JOIN #sku k ON k.SkuNo = g.SkuNo
JOIN #n u ON u.n < g.Uids;

/* ================= write ================= */
IF @DryRun = 0
BEGIN
    BEGIN TRANSACTION;

    TRUNCATE TABLE Inv.WMS_FILE_SOH_BARCODE;
    TRUNCATE TABLE Inb.WMS_FILE_INBOUND;
    TRUNCATE TABLE Inb.WMS_FILE_INBOUND_PO;
    TRUNCATE TABLE Mst.WMS_LOCATION_MASTER;

    INSERT Mst.WMS_LOCATION_MASTER (wlm_location, wlm_area_type, wlm_warehouse_id, wlm_parent, wlm_product_category,
        wlm_storage_environment, wlm_weight_value, wlm_volume_value, wlm_current_qty, wlm_location_status, wlm_is_deleted,
        wlm_sequence_number, wlm_location_type, wlm_storage_class, wlm_last_sync)
    SELECT wlm_location, wlm_area_type, wlm_warehouse_id, wlm_parent, wlm_product_category,
           wlm_storage_environment, wlm_weight_value, wlm_volume_value, NULL, wlm_location_status, 0,
           wlm_sequence_number, wlm_location_type, 'STD', CAST(@LastDate AS datetime2(0))
    FROM #master;

    INSERT Inv.WMS_FILE_SOH_BARCODE ([Date], Period, ClientId, Client, Location, LocationArea, PalletID, ProductCode,
        [Description], ProductCategory, ProductSubCategory, Batch, Mfg, [Exp], SerialNo, LotNo, TotalQty, UOM, BOENo,
        AvailableQty, AllocatedQty, NetWt, GrossWt, Volume, InventoryCategory, SerialNo2, SerialWeight, HoldQty, OnHold)
    SELECT [Date], Period, ClientId, Client, Location, LocationArea, PalletID, ProductCode,
           [Description], ProductCategory, ProductSubCategory, Batch, Mfg, [Exp], SerialNo, NULL, TotalQty, UOM, NULL,
           AvailableQty, AllocatedQty, NetWt, GrossWt, Volume, InventoryCategory, NULL, SerialWeight, HoldQty, OnHold
    FROM #soh
    ORDER BY [Date], Location, SerialNo;

    INSERT Inb.WMS_FILE_INBOUND_PO (ClientCode, InboundType, JobNumber, OutboundJobNumber, ConsigneeReference, BookingNumber,
        BookingStatus, JobStatus, BookingCreationDate, BookingDate, ProductCode, CustomerProductCode, ProductCategory,
        ProductSubCategory, ProductDescription, SerialNumber, ExpiryDate, QuantityValue, [Weight], UOM, GrossWeightValue,
        TotalPackages, TotalGrossWeight, SyncDate)
    SELECT ClientCode, InboundType, JobNumber, OutboundJobNumber, ConsigneeReference, BookingNumber,
           BookingStatus, JobStatus, BookingCreationDate, BookingDate, ProductCode, CustomerProductCode, ProductCategory,
           ProductSubCategory, ProductDescription, SerialNumber, ExpiryDate, QuantityValue, [Weight], UOM, GrossWeightValue,
           TotalPackages, TotalGrossWeight, SyncDate
    FROM #po
    ORDER BY BookingDate, BookingNumber, ProductCode;

    INSERT Inb.WMS_FILE_INBOUND (BookingNumber, ScanDate, BookingDate, CustomerCode, JobNumber, ProductCategory,
        ProductSubCategory, ProductCode, CustomerProductCode, PackageId, SuggestedLocation, ToLocation, ExpiryDate,
        GrossWeight, SerialNo, Quantity, GrnDate, CreatedAt)
    SELECT BookingNumber, ScanDate, BookingDate, CustomerCode, JobNumber, ProductCategory,
           ProductSubCategory, ProductCode, CustomerProductCode, PackageId, SuggestedLocation, ToLocation, ExpiryDate,
           GrossWeight, SerialNo, Quantity, GrnDate, GrnDate
    FROM #gr
    ORDER BY ScanDate, SerialNo;

    COMMIT TRANSACTION;
END

/* ================= summary ================= */
SELECT CASE WHEN @DryRun = 1 THEN 'DRY RUN: nothing written' ELSE 'written' END AS mode,
       DATEDIFF(millisecond, @Started, SYSDATETIME()) AS milliseconds,
       (SELECT COUNT(*) FROM #master WHERE wlm_area_type <> 'STAGING') AS bins,
       (SELECT COUNT(*) FROM #master WHERE wlm_area_type = 'STAGING') AS stagingLanes,
       (SELECT COUNT(*) FROM #pal) AS pallets,
       (SELECT COUNT(*) FROM #soh) AS sohRows,
       (SELECT COUNT(*) FROM #booking) AS bookings,
       (SELECT COUNT(*) FROM #po) AS poLines,
       (SELECT COUNT(*) FROM #gr) AS grRows;

SELECT [Date], COUNT(*) AS sohRows, COUNT(DISTINCT PalletID) AS pallets,
       COUNT(DISTINCT CASE WHEN LocationArea NOT IN ('STAGING', 'DOCK') THEN Location END) AS binsOccupied,
       CAST(100.0 * COUNT(DISTINCT CASE WHEN LocationArea NOT IN ('STAGING', 'DOCK') THEN Location END) / 7680 AS decimal(5, 1)) AS occPct,
       SUM(CASE WHEN LocationArea IN ('STAGING', 'DOCK') THEN 1 ELSE 0 END) AS rowsOutsideRacks
FROM #soh GROUP BY [Date] ORDER BY [Date];

SELECT LEFT(s.Location, 2) AS chamber, COUNT(DISTINCT s.Location) AS binsOccupied,
       CAST(100.0 * COUNT(DISTINCT s.Location) / 960 AS decimal(5, 1)) AS occPct,
       COUNT(DISTINCT s.PalletID) AS pallets, COUNT(DISTINCT s.ClientId) AS clients
FROM #soh s WHERE s.[Date] = @LastDate AND s.LocationArea NOT IN ('STAGING', 'DOCK')
GROUP BY LEFT(s.Location, 2) ORDER BY chamber;

SELECT ClientId, COUNT(DISTINCT PalletID) AS pallets,
       CAST(100.0 * COUNT(DISTINCT PalletID) / SUM(COUNT(DISTINCT PalletID)) OVER () AS decimal(5, 1)) AS sharePct,
       COUNT(DISTINCT LEFT(Location, 2)) AS chambers
FROM #soh WHERE [Date] = @LastDate GROUP BY ClientId ORDER BY pallets DESC;

SELECT LineKind, COUNT(*) AS poLines, CAST(SUM(QuantityValue) AS decimal(18, 0)) AS poQty, CAST(SUM(Q) AS decimal(18, 0)) AS grQty
FROM #po GROUP BY LineKind ORDER BY poLines DESC;
