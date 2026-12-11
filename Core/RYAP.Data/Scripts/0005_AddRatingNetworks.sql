-- Which network (a keyed hash of the visitor's address, never the address itself) each
-- rating came from, so one network can't stack a joke's score by clearing cookies.
-- Ratings from before this have none and count as they are.
ALTER TABLE Ratings ADD COLUMN NetworkId TEXT NULL;

CREATE INDEX IX_Ratings_JokeId_NetworkId ON Ratings (JokeId, NetworkId);
