-- Visitors rate jokes 0 to 5 (0 is the skull: "walk the plank").
-- One rating per joke per browser; rating again replaces it.
CREATE TABLE Ratings (
    JokeId     INTEGER NOT NULL REFERENCES Jokes (Id),
    VoterId    TEXT    NOT NULL,
    Stars      INTEGER NOT NULL CHECK (Stars BETWEEN 0 AND 5),
    RatedOnUtc TEXT    NOT NULL,
    PRIMARY KEY (JokeId, VoterId)
) WITHOUT ROWID;

CREATE INDEX IX_Ratings_VoterId ON Ratings (VoterId);
