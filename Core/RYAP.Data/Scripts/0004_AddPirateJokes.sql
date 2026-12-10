-- A couple dozen more, added December 2026: three folk classics (R–by’s, R–n–B and the
-- letter C) and the rest written in the house style. Ids are left to SQLite, since visitor
-- contributions may already have taken the next ones; a setup someone already sent in is skipped.

INSERT INTO Authors (Name, Location, Email, Status)
VALUES ('Anonymous', 'The Seven Seas', NULL, 1);

INSERT INTO Jokes (AuthorId, Question, Answer, AddedOn, UpdatedOn, Status)
SELECT author.Id, joke.column1, joke.column2, '2026-12-09', '2026-12-09T00:00:00.0000000Z', 2
FROM (VALUES
    ('Why can’t you run a sword through a pirate captain?', 'He’s wearing a suit of R–mor.'),
    ('Where does a pirate put his feet up after a long voyage?', 'In his R–mchair.'),
    ('Why did the pirate paint his parrot?', 'He fancied himself an R–tist.'),
    ('What did the ship’s doctor say about all that rum?', 'It’s hardening yer R–teries.'),
    ('How did the pirate win the mermaid’s heart?', 'With R–dent passion.'),
    ('Why was the pirate locked up after the fire in port?', 'He was an R–sonist.'),
    ('How does a castaway pirate find fresh water?', 'He digs an R–tesian well.'),
    ('Why did the pirate join Robin Hood’s band?', 'To learn R–chery.'),
    ('What’s a pirate’s favorite Texas critter?', 'The R–madillo.'),
    ('What does a pirate call the navy captain who chases him?', 'His R–chenemy.'),
    ('Where does a pirate keep his old treasure maps?', 'In the R–chives.'),
    ('Who married the pirate captain and his bride?', 'The R–chbishop.'),
    ('What kind of bread does a pirate buy?', 'R–tisan.'),
    ('What did the pirate steal from the museum?', 'A priceless R–tifact.'),
    ('Who’s a pirate’s favorite king?', 'King R–thur.'),
    ('What does a pirate drink on the golf course?', 'An R–nold Palmer.'),
    ('What does a pirate play on his harp?', 'R–peggios.'),
    ('What’s a pirate’s favorite gas?', 'R–gon.'),
    ('Why did the pirate take up tarot cards?', 'He loved the Major R–cana.'),
    ('Which Dickens character does a pirate like best?', 'The R–tful Dodger.'),
    ('Where do old pirates go to retire?', 'R–cadia.'),
    ('Which Greek mathematician did the pirate admire?', 'R–chimedes.'),
    ('Which philosopher does a pirate read?', 'R–istotle.'),
    ('Where does a pirate go for a roast beef sandwich?', 'R–by’s.'),
    ('What’s a pirate’s favorite kind of music?', 'R–n–B.'),
    ('What’s a pirate’s favorite letter?', 'Ye’d think it be the R, but his first love be the C.')
) AS joke
CROSS JOIN (
    SELECT Id FROM Authors
    WHERE Name = 'Anonymous' AND Location = 'The Seven Seas' AND Email IS NULL
    ORDER BY Id DESC
    LIMIT 1
) AS author
WHERE true
ON CONFLICT (Question) DO NOTHING;
