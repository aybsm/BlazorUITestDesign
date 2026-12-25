/*
    Origin.USP_INVENTORY_DASHBOARD

    Inventory dashboard data for one SOH snapshot date, in one call.
    Run this script yourself (SSMS) on the target database. It only creates or
    alters the procedure; the procedure itself only reads.

    Schema [Origin] holds the tables copied from production (reference data). The procedure
    lived in dbo, then Inv; this script removes the Inv copy and creates it in Origin.

    Parameters
        @Date     snapshot date (Origin.WMS_FILE_SOH_BARCODE.[Date]); required
        @Chamber  chamber for the location map, e.g. '07' or 'M1'; NULL = no map rows
        @Days     trend length in days ending at @Date, 1-90 (default 30)

    Result sets (always returned, always in this order)
        1  Summary           one row of headline numbers
        2  ByChamber         locations total/occupied per kind, chamber, location type
        3  ByLevel           locations total/occupied per kind and level
        4  ExpiryByClient    pallet lines per client and expiry bucket
        5  Trend             occupied locations, pallets, clients per snapshot date
        6  LocationMap       one row per location of @Chamber (empty when @Chamber is NULL)
        7  WeightByClient    pallet lines per client and weight status
        8  WeightIssues      up to 500 pallet lines with a weight problem

    Rules (from the 2026-12-01 data check)
        - One SOH row = one serial (UID). Never count rows as pallets.
        - NetWt / GrossWt are per pallet (+ product) and repeat on every serial row:
          take them once per PalletID + ProductCode. Per-UID weight is SerialWeight.
        - Locations: master rows with wlm_is_deleted = 0 and both type columns set,
          minus codes ending in '_del' (still flagged as not deleted in the master).
        - Location code: rack 'CCAABBLP' (chamber, aisle, bay, level 1 digit,
          pallet position 1 digit); mezzanine 'MxAABBLLPP' (level and position 2 digits).
*/
IF SCHEMA_ID(N'Origin') IS NULL
    EXEC (N'CREATE SCHEMA Origin AUTHORIZATION dbo;');
GO
DROP PROCEDURE IF EXISTS Inv.USP_INVENTORY_DASHBOARD;
GO
CREATE OR ALTER PROCEDURE Origin.USP_INVENTORY_DASHBOARD
    @Date    date,
    @Chamber varchar(10) = NULL,
    @Days    int = 30
AS
BEGIN
    SET NOCOUNT ON;

    IF @Date IS NULL
        THROW 50001, 'Parameter @Date is required.', 1;

    IF @Days IS NULL OR @Days < 1 OR @Days > 90
        THROW 50002, 'Parameter @Days must be between 1 and 90.', 1;

    IF NOT EXISTS (SELECT 1 FROM [Origin].[WMS_FILE_SOH_BARCODE] WITH (NOLOCK) WHERE [Date] = @Date)
        THROW 50003, 'There is no SOH snapshot for @Date.', 1;

    SET @Chamber = NULLIF(LTRIM(RTRIM(@Chamber)), '');

    DROP TABLE IF EXISTS #_temp_location;
    DROP TABLE IF EXISTS #_temp_soh;
    DROP TABLE IF EXISTS #_temp_location_stock;
    DROP TABLE IF EXISTS #_temp_pallet;
    DROP TABLE IF EXISTS #_temp_peer;
    DROP TABLE IF EXISTS #_temp_pallet_weight;

    /* ---------- locations (master) ---------- */
    SELECT
        m.Loc,
        m.LocType,
        k.Kind,
        CASE WHEN k.Kind IN ('RACK', 'MEZZANINE') THEN LEFT(m.Loc, 2) END                      AS Chamber,
        CASE WHEN k.Kind IN ('RACK', 'MEZZANINE') THEN SUBSTRING(m.Loc, 3, 2) END              AS Aisle,
        CASE WHEN k.Kind IN ('RACK', 'MEZZANINE') THEN SUBSTRING(m.Loc, 5, 2) END              AS Bay,
        CASE k.Kind WHEN 'RACK'      THEN CAST(SUBSTRING(m.Loc, 7, 1) AS int)
                    WHEN 'MEZZANINE' THEN CAST(SUBSTRING(m.Loc, 7, 2) AS int) END              AS LevelNo,
        CASE k.Kind WHEN 'RACK'      THEN CAST(SUBSTRING(m.Loc, 8, 1) AS int)
                    WHEN 'MEZZANINE' THEN CAST(SUBSTRING(m.Loc, 9, 2) AS int) END              AS PositionNo
    INTO #_temp_location
    FROM (
        SELECT
            RTRIM(b0.wlm_location) AS Loc,
            CASE
                WHEN b0.wlm_product_category = 'Mezzanine' THEN 'MEZZANINE'
                ELSE UPPER(b0.wlm_storage_environment)
            END AS LocType,
            ROW_NUMBER() OVER (PARTITION BY RTRIM(b0.wlm_location) ORDER BY (SELECT NULL)) AS rn
        FROM [Origin].[WMS_LOCATION_MASTER] b0 WITH (NOLOCK)
        WHERE b0.wlm_is_deleted = 0
          AND b0.wlm_product_category IS NOT NULL
          AND b0.wlm_storage_environment IS NOT NULL
          AND b0.wlm_location NOT LIKE '%[_]del'
    ) m
    CROSS APPLY (
        SELECT CASE
            WHEN m.Loc LIKE '[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'   THEN 'RACK'
            WHEN m.Loc LIKE 'M[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]' THEN 'MEZZANINE'
            ELSE 'OTHER'
        END AS Kind
    ) k
    WHERE m.rn = 1;

    CREATE CLUSTERED INDEX IX_loc ON #_temp_location (Loc);

    IF @Chamber IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM #_temp_location WHERE Chamber = @Chamber AND Kind IN ('RACK', 'MEZZANINE'))
        THROW 50004, 'Parameter @Chamber is not a known rack or mezzanine chamber.', 1;

    /* ---------- SOH rows of @Date ---------- */
    SELECT
        RTRIM(b0.Location)                                        AS Location,
        b0.ClientId,
        NULLIF(LTRIM(RTRIM(b0.PalletID)), '')                     AS PalletID,
        b0.ProductCode,
        b0.[Description],
        b0.UOM,
        TRY_CONVERT(date, b0.Exp)                                 AS Exp,
        TRY_CONVERT(decimal(18, 4), b0.TotalQty)                  AS TotalQty,
        TRY_CONVERT(decimal(18, 4), b0.AvailableQty)              AS AvailableQty,
        TRY_CONVERT(decimal(18, 4), b0.AllocatedQty)              AS AllocatedQty,
        TRY_CONVERT(decimal(18, 4), b0.HoldQty)                   AS HoldQty,
        TRY_CONVERT(decimal(18, 4), b0.NetWt)                     AS NetWt,
        TRY_CONVERT(decimal(18, 4), b0.GrossWt)                   AS GrossWt,
        TRY_CONVERT(decimal(18, 4), b0.SerialWeight)              AS SerialWeight,
        CASE WHEN CONVERT(varchar(10), b0.OnHold) IN ('1', 'TRUE', 'True', 'true') THEN 1 ELSE 0 END AS OnHold
    INTO #_temp_soh
    FROM [Origin].[WMS_FILE_SOH_BARCODE] b0 WITH (NOLOCK)
    WHERE b0.[Date] = @Date;

    /* ---------- stock per location ---------- */
    SELECT
        s.Location,
        COUNT(*)                     AS SerialRows,
        COUNT(DISTINCT s.PalletID)   AS Pallets,
        MIN(s.PalletID)              AS PalletID,
        COUNT(DISTINCT s.ClientId)   AS Clients,
        MIN(s.ClientId)              AS ClientId,
        COUNT(DISTINCT s.ProductCode) AS Products,
        MIN(s.ProductCode)           AS ProductCode,
        MIN(s.Exp)                   AS MinExp,
        MAX(CASE WHEN s.OnHold = 1 OR s.HoldQty > 0 THEN 1 ELSE 0 END) AS OnHold
    INTO #_temp_location_stock
    FROM #_temp_soh s
    GROUP BY s.Location;

    CREATE CLUSTERED INDEX IX_ls ON #_temp_location_stock (Location);

    /* ---------- pallet lines (PalletID + ProductCode) ---------- */
    SELECT
        s.PalletID,
        s.ProductCode,
        MIN(s.[Description])          AS [Description],
        MIN(s.ClientId)               AS ClientId,
        MIN(s.Location)               AS Location,
        MIN(s.UOM)                    AS UOM,
        COUNT(*)                      AS SerialRows,
        SUM(s.TotalQty)               AS Qty,
        COUNT(DISTINCT s.NetWt)       AS NetWtValues,
        MAX(s.NetWt)                  AS NetWt,
        MAX(s.GrossWt)                AS GrossWt,
        COUNT(s.SerialWeight)         AS SerialWeightRows,
        SUM(s.SerialWeight)           AS SumSerialWeight,
        MIN(s.Exp)                    AS MinExp,
        MAX(CASE WHEN s.OnHold = 1 OR s.HoldQty > 0 THEN 1 ELSE 0 END) AS OnHold
    INTO #_temp_pallet
    FROM #_temp_soh s
    WHERE s.PalletID IS NOT NULL
    GROUP BY s.PalletID, s.ProductCode;

    /* peer median kg per unit, from header-only lines of the same product */
    SELECT x.ProductCode, COUNT(*) AS PeerCount, MAX(x.Median) AS PeerKgPerUnit
    INTO #_temp_peer
    FROM (
        SELECT
            p.ProductCode,
            PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY p.NetWt / p.Qty) OVER (PARTITION BY p.ProductCode) AS Median
        FROM #_temp_pallet p
        WHERE p.SerialWeightRows = 0 AND p.NetWtValues = 1 AND p.NetWt > 0 AND p.Qty > 0
    ) x
    GROUP BY x.ProductCode;

    SELECT
        p.*,
        CASE WHEN p.Qty > 0 THEN p.NetWt / p.Qty END AS KgPerUnit,
        pr.PeerCount,
        pr.PeerKgPerUnit,
        w.WeightStatus,
        CASE
            WHEN w.WeightStatus IN ('VERIFIED', 'SERIAL_MISMATCH') AND p.SumSerialWeight > 0
                THEN CAST(p.NetWt / p.SumSerialWeight AS float)
            WHEN w.WeightStatus IN ('HEADER_OK', 'HEADER_OFF') AND pr.PeerKgPerUnit > 0
                THEN CAST(p.NetWt / p.Qty AS float) / pr.PeerKgPerUnit
        END AS Ratio
    INTO #_temp_pallet_weight
    FROM #_temp_pallet p
    LEFT JOIN #_temp_peer pr ON pr.ProductCode = p.ProductCode
    CROSS APPLY (
        SELECT CASE
            WHEN p.NetWtValues > 1                                                  THEN 'INCONSISTENT'
            WHEN p.SerialWeightRows > 0 AND p.SerialWeightRows < p.SerialRows       THEN 'PARTIAL_SERIAL'
            WHEN p.SerialWeightRows = p.SerialRows AND p.SumSerialWeight > 0
                 AND ABS(p.NetWt - p.SumSerialWeight) / p.SumSerialWeight <= 0.05   THEN 'VERIFIED'
            WHEN p.SerialWeightRows = p.SerialRows                                  THEN 'SERIAL_MISMATCH'
            WHEN ISNULL(p.NetWt, 0) = 0                                             THEN 'ZERO_WEIGHT'
            WHEN pr.PeerCount >= 3 AND p.Qty > 0
                 AND ABS(CAST(p.NetWt / p.Qty AS float) / NULLIF(pr.PeerKgPerUnit, 0) - 1) > 0.20 THEN 'HEADER_OFF'
            WHEN pr.PeerCount >= 3                                                  THEN 'HEADER_OK'
            ELSE 'HEADER_NO_PEER'
        END AS WeightStatus
    ) w;

    /* ---------- 1 Summary ---------- */
    SELECT
        @Date                                                                                  AS SnapshotDate,
        (SELECT COUNT(*) FROM #_temp_location WHERE Kind IN ('RACK', 'MEZZANINE'))              AS LocationsTotal,
        (SELECT COUNT(*) FROM #_temp_location l JOIN #_temp_location_stock st ON st.Location = l.Loc
          WHERE l.Kind IN ('RACK', 'MEZZANINE'))                                               AS LocationsOccupied,
        (SELECT COUNT(*) FROM #_temp_location WHERE Kind = 'RACK')                              AS RackTotal,
        (SELECT COUNT(*) FROM #_temp_location l JOIN #_temp_location_stock st ON st.Location = l.Loc
          WHERE l.Kind = 'RACK')                                                               AS RackOccupied,
        (SELECT COUNT(*) FROM #_temp_location WHERE Kind = 'MEZZANINE')                         AS MezzanineTotal,
        (SELECT COUNT(*) FROM #_temp_location l JOIN #_temp_location_stock st ON st.Location = l.Loc
          WHERE l.Kind = 'MEZZANINE')                                                          AS MezzanineOccupied,
        (SELECT COUNT(DISTINCT PalletID) FROM #_temp_soh WHERE PalletID IS NOT NULL)           AS Pallets,
        (SELECT COUNT(DISTINCT ClientId) FROM #_temp_soh)                                      AS Clients,
        (SELECT COUNT(DISTINCT ProductCode) FROM #_temp_soh)                                   AS Products,
        (SELECT COUNT(*) FROM #_temp_soh)                                                      AS SerialRows,
        (SELECT COUNT(*) FROM #_temp_soh WHERE PalletID IS NULL)                               AS SerialRowsWithoutPallet,
        (SELECT COUNT(DISTINCT PalletID) FROM #_temp_pallet WHERE MinExp < @Date)              AS PalletsExpired,
        (SELECT COUNT(DISTINCT PalletID) FROM #_temp_pallet
          WHERE MinExp >= @Date AND MinExp <= DATEADD(day, 30, @Date))                         AS PalletsExpiring30,
        (SELECT COUNT(DISTINCT PalletID) FROM #_temp_pallet WHERE OnHold = 1)                  AS PalletsOnHold,
        (SELECT COUNT(*) FROM #_temp_soh s
          WHERE NOT EXISTS (SELECT 1 FROM #_temp_location l WHERE l.Loc = s.Location))          AS SerialRowsOutsideMaster,
        (SELECT COUNT(DISTINCT s.PalletID) FROM #_temp_soh s
          WHERE s.PalletID IS NOT NULL
            AND NOT EXISTS (SELECT 1 FROM #_temp_location l WHERE l.Loc = s.Location))          AS PalletsOutsideMaster,
        (SELECT COUNT(DISTINCT s.PalletID) FROM #_temp_soh s
          JOIN #_temp_location l ON l.Loc = s.Location AND l.Kind = 'OTHER'
          WHERE s.PalletID IS NOT NULL)                                                        AS PalletsInOtherLocations,
        (SELECT COUNT(*) FROM #_temp_location_stock WHERE Clients > 1)                         AS LocationsWithMixedClients;

    /* ---------- 2 ByChamber ---------- */
    SELECT
        l.Kind,
        l.Chamber,
        l.LocType,
        COUNT(*)            AS LocationsTotal,
        COUNT(st.Location)  AS LocationsOccupied
    FROM #_temp_location l
    LEFT JOIN #_temp_location_stock st ON st.Location = l.Loc
    WHERE l.Kind IN ('RACK', 'MEZZANINE')
    GROUP BY l.Kind, l.Chamber, l.LocType
    ORDER BY l.Kind DESC, l.Chamber, l.LocType;

    /* ---------- 3 ByLevel ---------- */
    SELECT
        l.Kind,
        l.LevelNo,
        COUNT(*)            AS LocationsTotal,
        COUNT(st.Location)  AS LocationsOccupied
    FROM #_temp_location l
    LEFT JOIN #_temp_location_stock st ON st.Location = l.Loc
    WHERE l.Kind IN ('RACK', 'MEZZANINE')
    GROUP BY l.Kind, l.LevelNo
    ORDER BY l.Kind DESC, l.LevelNo;

    /* ---------- 4 ExpiryByClient ---------- */
    SELECT
        p.ClientId,
        b.Bucket,
        COUNT(*)                    AS PalletLines,
        COUNT(DISTINCT p.PalletID)  AS Pallets
    FROM #_temp_pallet p
    CROSS APPLY (
        SELECT CASE
            WHEN p.MinExp IS NULL                       THEN 'NO_EXP'
            WHEN p.MinExp < @Date                       THEN 'EXPIRED'
            WHEN DATEDIFF(day, @Date, p.MinExp) <= 7    THEN 'D0_7'
            WHEN DATEDIFF(day, @Date, p.MinExp) <= 30   THEN 'D8_30'
            WHEN DATEDIFF(day, @Date, p.MinExp) <= 90   THEN 'D31_90'
            ELSE 'D90_PLUS'
        END AS Bucket
    ) b
    GROUP BY p.ClientId, b.Bucket
    ORDER BY p.ClientId, b.Bucket;

    /* ---------- 5 Trend ---------- */
    DECLARE @From date = DATEADD(day, 1 - @Days, @Date);
    DECLARE @LocationsTotal int = (SELECT COUNT(*) FROM #_temp_location WHERE Kind IN ('RACK', 'MEZZANINE'));

    SELECT
        b0.[Date]                                                    AS SnapshotDate,
        @LocationsTotal                                              AS LocationsTotal,
        COUNT(DISTINCT l.Loc)                                        AS LocationsOccupied,
        COUNT(DISTINCT NULLIF(LTRIM(RTRIM(b0.PalletID)), ''))        AS Pallets,
        COUNT(DISTINCT b0.ClientId)                                  AS Clients,
        COUNT(*)                                                     AS SerialRows
    FROM [Origin].[WMS_FILE_SOH_BARCODE] b0 WITH (NOLOCK)
    LEFT JOIN #_temp_location l
           ON l.Loc = RTRIM(b0.Location)
          AND l.Kind IN ('RACK', 'MEZZANINE')
    WHERE b0.[Date] BETWEEN @From AND @Date
    GROUP BY b0.[Date]
    ORDER BY b0.[Date];

    /* ---------- 6 LocationMap ---------- */
    SELECT
        l.Loc,
        l.Kind,
        l.Chamber,
        l.Aisle,
        l.Bay,
        l.LevelNo,
        l.PositionNo,
        l.LocType,
        CAST(CASE WHEN st.Location IS NULL THEN 0 ELSE 1 END AS bit)  AS IsOccupied,
        CASE WHEN st.Clients > 1 THEN 'MIXED' ELSE st.ClientId END    AS ClientId,
        st.Clients                                                    AS ClientCount,
        st.Pallets,
        st.PalletID,
        st.Products,
        st.ProductCode,
        st.MinExp,
        DATEDIFF(day, @Date, st.MinExp)                               AS DaysToExp,
        CAST(ISNULL(st.OnHold, 0) AS bit)                             AS OnHold,
        st.SerialRows
    FROM #_temp_location l
    LEFT JOIN #_temp_location_stock st ON st.Location = l.Loc
    WHERE l.Chamber = @Chamber
      AND l.Kind IN ('RACK', 'MEZZANINE')
    ORDER BY l.Aisle, l.Bay, l.LevelNo, l.PositionNo;

    /* ---------- 7 WeightByClient ---------- */
    SELECT
        w.ClientId,
        w.WeightStatus,
        COUNT(*)                    AS PalletLines,
        COUNT(DISTINCT w.PalletID)  AS Pallets,
        SUM(ISNULL(w.NetWt, 0))     AS NetWt
    FROM #_temp_pallet_weight w
    GROUP BY w.ClientId, w.WeightStatus
    ORDER BY w.ClientId, w.WeightStatus;

    /* ---------- 8 WeightIssues ---------- */
    SELECT TOP (500)
        w.PalletID,
        w.ProductCode,
        w.[Description],
        w.ClientId,
        w.Location,
        w.UOM,
        w.SerialRows,
        w.Qty,
        w.NetWt,
        w.SumSerialWeight,
        w.KgPerUnit,
        w.PeerKgPerUnit,
        w.WeightStatus,
        w.Ratio
    FROM #_temp_pallet_weight w
    WHERE w.WeightStatus IN ('INCONSISTENT', 'SERIAL_MISMATCH', 'HEADER_OFF')
    ORDER BY
        CASE WHEN w.Ratio > 0 THEN ABS(LOG(w.Ratio)) END DESC,
        w.ClientId, w.PalletID;

    DROP TABLE IF EXISTS #_temp_location;
    DROP TABLE IF EXISTS #_temp_soh;
    DROP TABLE IF EXISTS #_temp_location_stock;
    DROP TABLE IF EXISTS #_temp_pallet;
    DROP TABLE IF EXISTS #_temp_peer;
    DROP TABLE IF EXISTS #_temp_pallet_weight;
END
GO

/* ---------------------------------------------------------------------------
   Optional, run only if you decide to (check existing indexes first):

   -- index for the date filter (snapshot + 30-day trend)
   -- IF NOT EXISTS (SELECT 1 FROM sys.indexes
   --                WHERE name = 'IX_WMS_FILE_SOH_BARCODE_Date'
   --                  AND object_id = OBJECT_ID('[Origin].[WMS_FILE_SOH_BARCODE]'))
   --     CREATE NONCLUSTERED INDEX IX_WMS_FILE_SOH_BARCODE_Date
   --         ON [Origin].[WMS_FILE_SOH_BARCODE] ([Date])
   --         INCLUDE (Location, ClientId, PalletID);

   -- permission for the API login (execute only)
   -- GRANT EXECUTE ON OBJECT::Origin.USP_INVENTORY_DASHBOARD TO [api_user];

   Quick test:
   -- EXEC Origin.USP_INVENTORY_DASHBOARD @Date = '2026-12-24', @Chamber = '07', @Days = 30;
--------------------------------------------------------------------------- */
