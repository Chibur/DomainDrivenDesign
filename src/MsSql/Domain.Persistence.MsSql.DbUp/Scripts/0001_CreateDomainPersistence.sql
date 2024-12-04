IF NOT EXISTS(SELECT 1 FROM [sys].[objects] WHERE name = 'AggregateStore')
CREATE TABLE [dbo].[AggregateStore] (
    [Id] BIGINT IDENTITY(1,1),
    [AggregateId] UNIQUEIDENTIFIER NOT NULL,
    [AggregateType] NVARCHAR(255) NOT NULL,
    [AggregateState] NVARCHAR(MAX) NOT NULL,
    [LastModified] DATETIMEOFFSET  NOT NULL,
    [LastDomainEventSequence] INT NOT NULL,

    CONSTRAINT [UC_AggregateStore_Id] PRIMARY KEY ([Id]),
    CONSTRAINT [UC_AggregateStore_AggregateId_AggregateType] UNIQUE ([AggregateId], [AggregateType])
)

IF NOT EXISTS(SELECT 1 FROM [sys].[indexes] WHERE name = 'IDX_AggregateStore_AggregateId_AggregateType')
CREATE INDEX [IDX_AggregateStore_AggregateId_AggregateType] ON [dbo].[AggregateStore] ([AggregateId], [AggregateType])

IF NOT EXISTS(SELECT 1 FROM [sys].[objects] WHERE name = 'UnpublishedEventStore')
CREATE TABLE [dbo].[UnpublishedEventStore] (
    [Id] BIGINT IDENTITY(1,1),
    [AggregateId] UNIQUEIDENTIFIER NOT NULL,
    [AggregateType] NVARCHAR(255) NOT NULL,
    [Sequence] INT NOT NULL,
    [EventType] VARCHAR(255),
    [Payload] NVARCHAR(MAX) NOT NULL,
    [Timestamp] DATETIMEOFFSET  NOT NULL,

    CONSTRAINT [UC_UnpublishedEventStore_Id] PRIMARY KEY ([Id]),
    CONSTRAINT [UC_UnpublishedEventStore_AggregateId_AggregateType_Sequence] UNIQUE ([AggregateId], [AggregateType], [Sequence])
)
