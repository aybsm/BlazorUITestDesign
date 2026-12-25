/*
    create_fake_tables.sql  (BlazorUITestDesignDb)

    Tables for the MADE-UP data, one per domain schema, with the same names and columns as the
    production copies in schema [Origin]. Types are tidied: codes (client, product, location,
    pallet, booking) are varchar of one size everywhere, dates are date/datetime2, and the location
    master has a primary key.

    Run it yourself (SSMS). Safe to run again: a table that already exists is left as it is.
    Fill the tables with generate_fake_data.sql.
*/
USE BlazorUITestDesignDb;
GO
IF SCHEMA_ID(N'Mst') IS NULL EXEC (N'CREATE SCHEMA Mst AUTHORIZATION dbo;');
IF SCHEMA_ID(N'Inv') IS NULL EXEC (N'CREATE SCHEMA Inv AUTHORIZATION dbo;');
IF SCHEMA_ID(N'Inb') IS NULL EXEC (N'CREATE SCHEMA Inb AUTHORIZATION dbo;');
IF SCHEMA_ID(N'Oub') IS NULL EXEC (N'CREATE SCHEMA Oub AUTHORIZATION dbo;');
IF SCHEMA_ID(N'Dlv') IS NULL EXEC (N'CREATE SCHEMA Dlv AUTHORIZATION dbo;');
GO

/* ---------- Mst: location master ---------- */
IF OBJECT_ID(N'Mst.WMS_LOCATION_MASTER', N'U') IS NULL
CREATE TABLE Mst.WMS_LOCATION_MASTER (
    wlm_location            varchar(20)    NOT NULL CONSTRAINT PK_WMS_LOCATION_MASTER PRIMARY KEY,
    wlm_area_type           varchar(20)    NULL,
    wlm_warehouse_id        varchar(20)    NULL,
    wlm_parent              varchar(20)    NULL,
    wlm_product_category    varchar(40)    NULL,
    wlm_storage_environment varchar(20)    NULL,
    wlm_weight_value        decimal(18, 3) NULL,
    wlm_volume_value        decimal(18, 3) NULL,
    wlm_current_qty         decimal(18, 3) NULL,
    wlm_location_status     bit            NULL,
    wlm_is_deleted          bit            NOT NULL CONSTRAINT DF_WMS_LOCATION_MASTER_is_deleted DEFAULT (0),
    wlm_sequence_number     int            NULL,
    wlm_location_type       varchar(20)    NULL,
    wlm_storage_class       varchar(20)    NULL,
    wlm_last_sync           datetime2(0)   NULL
);
GO

/* ---------- Inv: stock on hand, one row per serial (UID) per snapshot date ---------- */
IF OBJECT_ID(N'Inv.WMS_FILE_SOH_BARCODE', N'U') IS NULL
BEGIN
    CREATE TABLE Inv.WMS_FILE_SOH_BARCODE (
        Id                 bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Inv_WMS_FILE_SOH_BARCODE PRIMARY KEY,
        [Date]             date           NOT NULL,
        Period             char(6)        NULL,
        ClientId           varchar(20)    NULL,
        Client             nvarchar(200)  NULL,
        Location           varchar(20)    NULL,
        LocationArea       varchar(20)    NULL,
        PalletID           varchar(30)    NULL,
        ProductCode        varchar(30)    NULL,
        [Description]      nvarchar(200)  NULL,
        ProductCategory    nvarchar(100)  NULL,
        ProductSubCategory nvarchar(100)  NULL,
        Batch              varchar(30)    NULL,
        Mfg                date           NULL,
        [Exp]              date           NULL,
        SerialNo           varchar(40)    NULL,
        LotNo              varchar(30)    NULL,
        TotalQty           decimal(18, 2) NULL,
        UOM                varchar(10)    NULL,
        BOENo              varchar(30)    NULL,
        AvailableQty       decimal(18, 2) NULL,
        AllocatedQty       decimal(18, 2) NULL,
        NetWt              decimal(18, 2) NULL,
        GrossWt            decimal(18, 2) NULL,
        Volume             decimal(18, 3) NULL,
        InventoryCategory  varchar(20)    NULL,
        SerialNo2          varchar(40)    NULL,
        SerialWeight       decimal(18, 2) NULL,
        HoldQty            decimal(18, 2) NULL,
        OnHold             varchar(9)     NULL
    );
    -- Lean index for the snapshot date filter (the dashboard reads one date plus the trend range).
    CREATE NONCLUSTERED INDEX IX_Inv_WMS_FILE_SOH_BARCODE_Date
        ON Inv.WMS_FILE_SOH_BARCODE ([Date], ClientId) INCLUDE (Location, PalletID, ProductCode);
END
GO

/* ---------- Inb: purchase order / booking lines ---------- */
IF OBJECT_ID(N'Inb.WMS_FILE_INBOUND_PO', N'U') IS NULL
BEGIN
    CREATE TABLE Inb.WMS_FILE_INBOUND_PO (
        Id                  bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Inb_WMS_FILE_INBOUND_PO PRIMARY KEY,
        ClientCode          varchar(20)    NULL,
        InboundType         varchar(20)    NOT NULL,
        JobNumber           varchar(30)    NULL,
        OutboundJobNumber   varchar(30)    NULL,
        ConsigneeReference  varchar(50)    NULL,
        BookingNumber       varchar(30)    NULL,
        BookingStatus       varchar(20)    NULL,
        JobStatus           varchar(20)    NULL,
        BookingCreationDate datetime2(0)   NULL,
        BookingDate         datetime2(0)   NULL,
        ProductCode         varchar(30)    NULL,
        CustomerProductCode varchar(30)    NULL,
        ProductCategory     nvarchar(100)  NULL,
        ProductSubCategory  nvarchar(100)  NULL,
        ProductDescription  nvarchar(250)  NULL,
        SerialNumber        varchar(40)    NULL,
        ExpiryDate          date           NULL,
        QuantityValue       decimal(19, 5) NULL,
        [Weight]            decimal(19, 5) NULL,
        UOM                 varchar(10)    NULL,
        GrossWeightValue    decimal(19, 5) NULL,
        TotalPackages       decimal(19, 5) NULL,
        TotalGrossWeight    decimal(19, 5) NULL,
        SyncDate            datetime2(0)   NULL
    );
    CREATE NONCLUSTERED INDEX IX_Inb_WMS_FILE_INBOUND_PO_Booking ON Inb.WMS_FILE_INBOUND_PO (BookingNumber, ProductCode);
END
GO

/* ---------- Inb: goods receipt, one row per scanned serial (UID) ---------- */
IF OBJECT_ID(N'Inb.WMS_FILE_INBOUND', N'U') IS NULL
BEGIN
    CREATE TABLE Inb.WMS_FILE_INBOUND (
        Id                  bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Inb_WMS_FILE_INBOUND PRIMARY KEY,
        BookingNumber       varchar(30)    NULL,
        ScanDate            datetime2(0)   NULL,
        BookingDate         date           NULL,
        CustomerCode        varchar(20)    NULL,
        JobNumber           varchar(30)    NULL,
        ProductCategory     nvarchar(100)  NULL,
        ProductSubCategory  nvarchar(100)  NULL,
        ProductCode         varchar(30)    NULL,
        CustomerProductCode varchar(30)    NULL,
        PackageId           varchar(30)    NULL,
        SuggestedLocation   varchar(20)    NULL,
        ToLocation          varchar(20)    NULL,
        ExpiryDate          date           NULL,
        GrossWeight         decimal(18, 2) NULL,
        SerialNo            varchar(40)    NULL,
        Quantity            decimal(18, 2) NULL,
        GrnDate             datetime2(0)   NULL,
        CreatedAt           datetime2(0)   NULL
    );
    CREATE NONCLUSTERED INDEX IX_Inb_WMS_FILE_INBOUND_Booking ON Inb.WMS_FILE_INBOUND (BookingNumber, ProductCode);
    CREATE NONCLUSTERED INDEX IX_Inb_WMS_FILE_INBOUND_ScanDate ON Inb.WMS_FILE_INBOUND (ScanDate) INCLUDE (CustomerCode, ToLocation, Quantity);
END
GO

/* ---------- Oub: outbound orders (left empty for now) ---------- */
IF OBJECT_ID(N'Oub.WMS_FILE_OUTBOUND', N'U') IS NULL
CREATE TABLE Oub.WMS_FILE_OUTBOUND (
    Id                     bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Oub_WMS_FILE_OUTBOUND PRIMARY KEY,
    PONo                   varchar(30)    NULL,
    Client                 varchar(20)    NULL,
    JobNumber              varchar(30)    NULL,
    BookingNumber          varchar(30)    NULL,
    BookingStatus          varchar(20)    NULL,
    BookingDate            date           NULL,
    ConsigneeCode          varchar(30)    NULL,
    Consignee              nvarchar(200)  NULL,
    ChannelType            varchar(20)    NULL,
    Product                varchar(30)    NULL,
    ProductDescription     nvarchar(250)  NULL,
    ConversionFactor       int            NULL,
    SoWt                   decimal(18, 2) NULL,
    SoQty                  decimal(18, 2) NULL,
    ReleaseWt              decimal(18, 2) NULL,
    ReleaseQty             decimal(18, 2) NULL,
    PickQty                decimal(18, 2) NULL,
    PickConfirmedQty       decimal(18, 2) NULL,
    PickConfirmedWT        decimal(18, 2) NULL,
    PickdMovWt             decimal(18, 2) NULL,
    PickMovQty             decimal(18, 2) NULL,
    RejectedWt             decimal(18, 2) NULL,
    RejectedQty            decimal(18, 2) NULL,
    RejectByCompleteQty    decimal(18, 2) NULL,
    RejectByCompleteWeight decimal(18, 2) NULL,
    ShortPickMov           decimal(18, 2) NULL,
    ShortPickMovWt         decimal(18, 2) NULL,
    PackQty                decimal(18, 2) NULL,
    DispatchWeight         decimal(18, 2) NULL,
    DispQty                decimal(18, 2) NULL,
    DispatchDate           date           NULL,
    PodQty                 decimal(18, 2) NULL,
    PodDate                date           NULL,
    ReturnQty              decimal(18, 2) NULL,
    ReturnReason           nvarchar(200)  NULL,
    ReturnJobNo            varchar(30)    NULL,
    BackWt                 decimal(18, 2) NULL,
    BtwQty                 decimal(18, 2) NULL,
    BtwReason              nvarchar(200)  NULL,
    JobStatus              varchar(20)    NULL,
    PerFulfill             decimal(18, 2) NULL,
    PerFulfillCalculation  varchar(100)   NULL,
    CreatedAt              datetime2(0)   NULL
);
GO

/* ---------- Dlv: proof of delivery (left empty for now) ---------- */
IF OBJECT_ID(N'Dlv.WMS_FILE_POD', N'U') IS NULL
CREATE TABLE Dlv.WMS_FILE_POD (
    Id                bigint IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Dlv_WMS_FILE_POD PRIMARY KEY,
    SoNo              varchar(30)    NULL,
    OutboundOrderWms  varchar(30)    NULL,
    ShipPointCode     varchar(30)    NULL,
    ShipPointDesc     nvarchar(200)  NULL,
    ShipmentNumber    varchar(30)    NULL,
    OrderDate         date           NULL,
    DeliveryDate      date           NULL,
    PodDate           date           NULL,
    PodLastModified   date           NULL,
    CustSkuCode       varchar(30)    NULL,
    SkuCode           varchar(30)    NULL,
    SkuDesc           nvarchar(200)  NULL,
    Barcode           varchar(40)    NULL,
    ShipementCar      decimal(18, 2) NULL,   -- spelled as in the source system
    ShipementPac      decimal(18, 2) NULL,
    ShipementKg       decimal(18, 2) NULL,
    ReceivedCar       decimal(18, 2) NULL,
    ReceivedPac       decimal(18, 2) NULL,
    ReceivedKg        decimal(18, 2) NULL,
    RejectedCar       decimal(18, 2) NULL,
    RejectedPac       decimal(18, 2) NULL,
    RejectedKg        decimal(18, 2) NULL,
    ReasonCode        varchar(20)    NULL,
    ReasonDesc        nvarchar(200)  NULL,
    StatusPod         varchar(20)    NULL,
    Redelivery        varchar(10)    NULL,
    RedeliveryAttempt int            NULL
);
GO

-- Check
SELECT s.name AS [schema], t.name AS [table]
FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE s.name IN (N'Mst', N'Inv', N'Inb', N'Oub', N'Dlv')
ORDER BY s.name, t.name;
