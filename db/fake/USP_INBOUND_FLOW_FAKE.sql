/*
    Inv.USP_INBOUND_FLOW  (made-up data)

    Inbound flow for a Sankey: client -> chamber type (accepted goods) or outcome (rejected, not received,
    pending) -> chamber.
    Reads the made-up tables [Inb].[WMS_FILE_INBOUND_PO] (booking lines), [Inb].[WMS_FILE_INBOUND]
    (goods receipt, one row per scanned UID) and [Mst].[WMS_LOCATION_MASTER] (type of the GR location).
    Run it yourself (SSMS); the procedure only reads.

    Parameters
        @Date   last booking date of the period; required
        @Days   period length in days ending at @Date, 1-90 (default 7)

    The period picks booking lines by BookingDate. Each line (BookingNumber + ProductCode) is
    matched with all GR rows of the same booking and product, whatever their scan date.

    Unit: kg. Quantities mix units (BAG, CAR, PAC, ...), so every quantity is turned into kg with
    the line's own kg per unit (PO Weight / PO QuantityValue). Received and rejected kg then use
    the same measure.

    Chamber type: as on the dashboard, from the location master: 'Mezzanine' when the product category
    is Mezzanine, otherwise the storage environment (Frozen, Chiller, Ambient). A GR location that is
    not in the master is type 'Other'.

    What a line becomes
        Accepted       GR quantity, split per chamber type and chamber of the GR ToLocation (over-receipts count in full)
        Rejected       PO minus GR when some, but not all, arrived
        Not received   nothing arrived and the job is closed
        Pending        nothing arrived yet and the job is still Open

    Result sets (always in this order)
        1  Summary   one row: period, lines, bookings, kg per outcome
        2  Links     Sankey links: Level 1 client -> chamber type (accepted kg) and client -> Rejected /
                     Not received / Pending, Level 2 chamber type -> chamber. There is no Accepted node:
                     accepted goods go straight to their chamber type.
        3  ByClient  kg per client and outcome, reject share of booked kg
*/
USE BlazorUITestDesignDb;
GO
CREATE OR ALTER PROCEDURE Inv.USP_INBOUND_FLOW
    @Date date,
    @Days int = 7
AS
BEGIN
    SET NOCOUNT ON;

    IF @Date IS NULL
        THROW 50001, 'Parameter @Date is required.', 1;

    IF @Days IS NULL OR @Days < 1 OR @Days > 90
        THROW 50002, 'Parameter @Days must be between 1 and 90.', 1;

    DECLARE @From date = DATEADD(day, 1 - @Days, @Date);

    DROP TABLE IF EXISTS #_temp_line;
    DROP TABLE IF EXISTS #_temp_gr;
    DROP TABLE IF EXISTS #_temp_part;

    /* ---------- booking lines of the period ---------- */
    SELECT
        po.BookingNumber,
        po.ProductCode,
        MIN(po.ClientCode)                          AS ClientCode,
        SUM(po.QuantityValue)                       AS PoQty,
        SUM(po.[Weight])                            AS PoKg,
        CASE WHEN SUM(po.QuantityValue) > 0
             THEN SUM(po.[Weight]) / SUM(po.QuantityValue) END AS KgPerUnit,
        MAX(CASE WHEN po.JobStatus = 'Open' THEN 1 ELSE 0 END) AS IsOpen
    INTO #_temp_line
    FROM [Inb].[WMS_FILE_INBOUND_PO] po WITH (NOLOCK)
    WHERE CAST(po.BookingDate AS date) BETWEEN @From AND @Date
    GROUP BY po.BookingNumber, po.ProductCode;

    IF NOT EXISTS (SELECT 1 FROM #_temp_line)
        THROW 50003, 'There are no booking lines in that period.', 1;

    CREATE CLUSTERED INDEX IX_line ON #_temp_line (BookingNumber, ProductCode);

    /* ---------- received quantity per line, chamber type and chamber ---------- */
    SELECT
        gr.BookingNumber,
        gr.ProductCode,
        ISNULL(t.ChamberType, 'Other') AS ChamberType,
        c.Chamber,
        SUM(gr.Quantity) AS GrQty
    INTO #_temp_gr
    FROM [Inb].[WMS_FILE_INBOUND] gr WITH (NOLOCK)
    JOIN #_temp_line l ON l.BookingNumber = gr.BookingNumber AND l.ProductCode = gr.ProductCode
    CROSS APPLY (
        SELECT CASE
            WHEN RTRIM(gr.ToLocation) LIKE '[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'         THEN 'C' + LEFT(gr.ToLocation, 2)
            WHEN RTRIM(gr.ToLocation) LIKE 'M[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'   THEN LEFT(gr.ToLocation, 2)
            ELSE 'Other location'
        END AS Chamber
    ) c
    OUTER APPLY (
        SELECT TOP (1)
            CASE WHEN m.wlm_product_category = 'Mezzanine' THEN 'Mezzanine'
                 ELSE UPPER(LEFT(m.wlm_storage_environment, 1)) + LOWER(SUBSTRING(m.wlm_storage_environment, 2, 40)) END AS ChamberType
        FROM [Mst].[WMS_LOCATION_MASTER] m WITH (NOLOCK)
        WHERE m.wlm_location = RTRIM(gr.ToLocation)
          AND m.wlm_is_deleted = 0
          AND m.wlm_product_category IS NOT NULL
          AND m.wlm_storage_environment IS NOT NULL
    ) t
    GROUP BY gr.BookingNumber, gr.ProductCode, ISNULL(t.ChamberType, 'Other'), c.Chamber;

    /* ---------- every line split into its outcomes, in kg ---------- */
    SELECT l.ClientCode, CAST('Accepted' AS varchar(20)) AS Outcome, g.ChamberType, g.Chamber,
           CAST(g.GrQty * l.KgPerUnit AS decimal(18, 2)) AS Kg,
           l.BookingNumber, l.ProductCode
    INTO #_temp_part
    FROM #_temp_line l
    JOIN #_temp_gr g ON g.BookingNumber = l.BookingNumber AND g.ProductCode = l.ProductCode

    UNION ALL
    SELECT l.ClientCode,
           CASE WHEN r.GrQty > 0 THEN 'Rejected' WHEN l.IsOpen = 1 THEN 'Pending' ELSE 'Not received' END,
           NULL,
           NULL,
           CAST((l.PoQty - ISNULL(r.GrQty, 0)) * l.KgPerUnit AS decimal(18, 2)),
           l.BookingNumber, l.ProductCode
    FROM #_temp_line l
    OUTER APPLY (SELECT SUM(g.GrQty) AS GrQty FROM #_temp_gr g
                 WHERE g.BookingNumber = l.BookingNumber AND g.ProductCode = l.ProductCode) r
    WHERE l.PoQty > ISNULL(r.GrQty, 0);

    /* ---------- 1 Summary ---------- */
    SELECT
        @From                                                                        AS FromDate,
        @Date                                                                        AS ToDate,
        (SELECT COUNT(*) FROM #_temp_line)                                           AS PoLines,
        (SELECT COUNT(DISTINCT BookingNumber) FROM #_temp_line)                      AS Bookings,
        (SELECT COUNT(DISTINCT ClientCode) FROM #_temp_line)                         AS Clients,
        (SELECT CAST(SUM(PoKg) AS decimal(18, 2)) FROM #_temp_line)                  AS PoKg,
        ISNULL((SELECT SUM(Kg) FROM #_temp_part WHERE Outcome = 'Accepted'), 0)      AS AcceptedKg,
        ISNULL((SELECT SUM(Kg) FROM #_temp_part WHERE Outcome = 'Rejected'), 0)      AS RejectedKg,
        ISNULL((SELECT SUM(Kg) FROM #_temp_part WHERE Outcome = 'Not received'), 0)  AS NotReceivedKg,
        ISNULL((SELECT SUM(Kg) FROM #_temp_part WHERE Outcome = 'Pending'), 0)       AS PendingKg;

    /* ---------- 2 Links ---------- */
    SELECT 1 AS [Level], ClientCode AS Source,
           CASE WHEN Outcome = 'Accepted' THEN ChamberType ELSE Outcome END AS Target,
           SUM(Kg) AS Kg,
           COUNT(DISTINCT CONCAT(BookingNumber, '|', ProductCode)) AS Lines
    FROM #_temp_part
    GROUP BY ClientCode, CASE WHEN Outcome = 'Accepted' THEN ChamberType ELSE Outcome END
    UNION ALL
    SELECT 2, ChamberType, Chamber, SUM(Kg),
           COUNT(DISTINCT CONCAT(BookingNumber, '|', ProductCode))
    FROM #_temp_part
    WHERE Outcome = 'Accepted'
    GROUP BY ChamberType, Chamber
    ORDER BY [Level], Source, Target;

    /* ---------- 3 ByClient ---------- */
    SELECT
        l.ClientCode,
        l.PoLines,
        l.PoKg,
        ISNULL(p.AcceptedKg, 0)     AS AcceptedKg,
        ISNULL(p.RejectedKg, 0)     AS RejectedKg,
        ISNULL(p.NotReceivedKg, 0)  AS NotReceivedKg,
        ISNULL(p.PendingKg, 0)      AS PendingKg,
        CAST(CASE WHEN l.PoKg > 0 THEN 100.0 * ISNULL(p.RejectedKg, 0) / l.PoKg END AS decimal(5, 1)) AS RejectedPct
    FROM (SELECT ClientCode, COUNT(*) AS PoLines, CAST(SUM(PoKg) AS decimal(18, 2)) AS PoKg
          FROM #_temp_line GROUP BY ClientCode) l
    LEFT JOIN (SELECT ClientCode,
                      SUM(CASE WHEN Outcome = 'Accepted'     THEN Kg END) AS AcceptedKg,
                      SUM(CASE WHEN Outcome = 'Rejected'     THEN Kg END) AS RejectedKg,
                      SUM(CASE WHEN Outcome = 'Not received' THEN Kg END) AS NotReceivedKg,
                      SUM(CASE WHEN Outcome = 'Pending'      THEN Kg END) AS PendingKg
               FROM #_temp_part GROUP BY ClientCode) p ON p.ClientCode = l.ClientCode
    ORDER BY l.PoKg DESC;

    DROP TABLE IF EXISTS #_temp_line;
    DROP TABLE IF EXISTS #_temp_gr;
    DROP TABLE IF EXISTS #_temp_part;
END
GO

/* ---------------------------------------------------------------------------
   Quick test:
   -- EXEC Inv.USP_INBOUND_FLOW @Date = '2026-12-24', @Days = 7;
--------------------------------------------------------------------------- */
