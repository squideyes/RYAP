CREATE TABLE Authors (
    Id       INTEGER PRIMARY KEY,
    Name     TEXT    NOT NULL,
    Location TEXT    NOT NULL,
    Email    TEXT    NULL COLLATE NOCASE UNIQUE,
    Status   INTEGER NOT NULL DEFAULT 1 CHECK (Status IN (1, 2))  -- AuthorStatus
);

CREATE TABLE Jokes (
    Id        INTEGER PRIMARY KEY,
    AuthorId  INTEGER NOT NULL REFERENCES Authors (Id),
    Question  TEXT    NOT NULL COLLATE NOCASE UNIQUE,
    Answer    TEXT    NOT NULL,
    AddedOn   TEXT    NOT NULL,  -- yyyy-MM-dd
    UpdatedOn TEXT    NOT NULL,  -- ISO 8601, UTC
    Status    INTEGER NOT NULL CHECK (Status IN (1, 2, 3))  -- JokeStatus
);

CREATE INDEX IX_Jokes_AuthorId ON Jokes (AuthorId);
CREATE INDEX IX_Jokes_Status ON Jokes (Status);
