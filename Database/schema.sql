PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Admins (
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    Username TEXT NOT NULL COLLATE NOCASE UNIQUE,
    DisplayName TEXT NOT NULL,
    Salt TEXT NOT NULL,
    Hash TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Equipment (
    Id TEXT PRIMARY KEY NOT NULL COLLATE NOCASE,
    Name TEXT NOT NULL,
    Category TEXT NOT NULL CHECK (Category IN ('Electronic', 'Non-Electronic')),
    Notes TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Students (
    Id TEXT PRIMARY KEY NOT NULL COLLATE NOCASE,
    Name TEXT NOT NULL,
    Course TEXT NOT NULL,
    Section TEXT NOT NULL
);

-- Dates are stored as local DateTime ticks to preserve deadline precision.
CREATE TABLE IF NOT EXISTS Loans (
    Id INTEGER PRIMARY KEY,
    Requisition TEXT NOT NULL,
    StudentId TEXT NOT NULL REFERENCES Students(Id),
    BorrowedAt INTEGER NOT NULL,
    DueAt INTEGER NOT NULL CHECK (DueAt > BorrowedAt),
    IssuedBy INTEGER REFERENCES Admins(Id)
);

CREATE TABLE IF NOT EXISTS LoanItems (
    Id INTEGER PRIMARY KEY,
    LoanId INTEGER NOT NULL REFERENCES Loans(Id),
    EquipmentId TEXT NOT NULL COLLATE NOCASE REFERENCES Equipment(Id),
    ReturnedAt INTEGER,
    ReceivedBy INTEGER REFERENCES Admins(Id),
    UNIQUE (LoanId, EquipmentId)
);

CREATE UNIQUE INDEX IF NOT EXISTS OneOpenLoanPerItem
    ON LoanItems(EquipmentId) WHERE ReturnedAt IS NULL;
CREATE INDEX IF NOT EXISTS LoansByStudent ON Loans(StudentId);
CREATE INDEX IF NOT EXISTS HistoryByEquipment ON LoanItems(EquipmentId);
