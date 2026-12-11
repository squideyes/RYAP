-- More jokes, added December 2026: pirate jokes going round the web, found on joke pages
-- such as painfulpuns.com, littledayout.com, scarymommy.com, upjoke.com, barrypopik.com,
-- aol.com, yahoo.com and enchantedlearning.com. Most of them turn up on several sites, and
-- nobody knows who first told them. The "arrr" sounds are spelled the site's way (R–t, Sh–R–ks).
-- Ids are left to SQLite, since visitor contributions may already have taken the next ones;
-- a setup someone already sent in is skipped.

INSERT INTO Authors (Name, Location, Email, Status)
VALUES ('Anonymous', 'The Seven Seas', NULL, 1);

INSERT INTO Jokes (AuthorId, Question, Answer, AddedOn, UpdatedOn, Status)
SELECT author.Id, joke.column1, joke.column2, '2026-12-09', '2026-12-09T00:00:00.0000000Z', 2
FROM (VALUES
    ('Where does a pirate go for a roast beef sandwich?', 'R–by’s.'),
    ('What’s a pirate’s favorite kind of music?', 'R–n–B.'),
    ('What’s a pirate’s favorite letter?', 'Ye’d think it be the R, but his first love be the C.'),
    ('What’s a pirate’s favorite subject in school?', 'R–t!'),
    ('How do you save a dying pirate?', 'CP–R!'),
    ('What is a pirate’s favorite musical instrument?', 'The guit–R.'),
    ('Where do pirates keep their valuables?', 'In a j–R.'),
    ('What is a pirate’s favorite element?', 'R–gon.'),
    ('What does a vegan pirate do in jail?', 'St–R–ve!'),
    ('What’s a pirate’s favorite kind of food?', 'B–R–B–Q!'),
    ('What are pirates afraid of?', 'The d–R–k!'),
    ('What’s a pirate’s favorite cheese?', 'Chedd–R!'),
    ('Why did the pirate go to school?', 'To improve his R–ticulation.'),
    ('When ashore, where does a pirate put his automobile?', 'In a c–R p–R–k.'),
    ('Which planet is the favorite of pirates?', 'M–R–s.'),
    ('Why do pirates like the game of golf?', 'They always shoot p–R.'),
    ('How does a pirate declutter his vessel?', 'He has a y–R–d sale!'),
    ('What’s a pirate’s favorite drink?', 'R–C Cola!'),
    ('What is a pirate’s favorite comic book company?', 'You may’ve thought it was M–R–vel, but his first love is always DC.'),
    ('What did the pirate get his daughter for Christmas?', 'A B–R–bie doll.'),
    ('What did the pirate use to get to the top of the Empire State Building?', 'The elevat–R!'),
    ('What type of wrestling matches do pirates like the most?', 'No holds b–R–red.'),
    ('What do you call a selfish pirate?', 'Extremely R–rogant.'),
    ('What is a pirate’s favorite dessert?', 'Peach cobbl–R!'),
    ('Where do pirates store their computer data?', 'In an R–ray.'),
    ('Who is the best pirate actress?', 'Judy G–R–land.'),
    ('What is a pirate’s preferred lodging on vacation?', 'An R–B–n–B.'),
    ('What is a pirate’s favorite article of clothing?', 'His sc–R–f.'),
    ('What’s a pirate’s least favourite drink?', 'Vineg–R!'),
    ('Where do pirates live?', 'In an ap–R–tment.'),
    ('Who do pirates call if they break a leg?', 'Their c–R–penter!'),
    ('What does a pirate chef add to a plate to make it look nice?', 'A g–R–nish!'),
    ('What do pirates usually order at Italian restaurants?', 'Chicken P–R–mesan!'),
    ('Which kind of handcrafted loaves are pirate bakers famous for?', 'R–tisan bread.'),
    ('Where can a pirate get a haircut?', 'At the b–R–bershop.'),
    ('Why is Donkey Kong still a pirate’s favorite video game?', 'It’s b–R–rels of fun!'),
    ('Which street does a pirate travel when in town on shore leave?', 'The main R–tery.'),
    ('Why couldn’t the pirate eat c–R–rot cake?', 'He was on a low-c–R–b diet.'),
    ('How do pirate chefs cook their pasta?', 'R–dente.'),
    ('What does a dapper pirate wear when there’s a chill in the air?', 'A c–R–digan sweater.'),
    ('What kind of animal does a pirate keep as a pet?', 'An R–madillo.'),
    ('Why did one pirate move to Russia?', 'He wanted to become a cz–R!'),
    ('Why did the pirate go to acting school?', 'He wanted a p–R–t in the next Pirates of the Caribbean movie.'),
    ('Why couldn’t the pirate play cards?', 'He was sitting on the deck.'),
    ('How much does it cost for a pirate to get his ears pierced?', 'A buccaneer.'),
    ('How much did the pirate pay for his peg and hook?', 'An arm and a leg.'),
    ('What did the pirate say when he turned 80?', '“Aye, matey!”'),
    ('When should a pirate buy a ship?', 'When it’s on sail.'),
    ('How do you make a pirate furious?', 'Take away the p.'),
    ('How do pirates prefer to communicate?', 'Aye to aye!'),
    ('Why don’t you ever see a pirate cry?', 'When they do, it’s a private tear!'),
    ('Who did the ghost pirate hire to repair his boat?', 'A skeleton crew!'),
    ('What do you call 3.14 men out at sea?', 'Pi-rates!')
) AS joke
CROSS JOIN (
    SELECT Id FROM Authors
    WHERE Name = 'Anonymous' AND Location = 'The Seven Seas' AND Email IS NULL
    ORDER BY Id DESC
    LIMIT 1
) AS author
WHERE true
ON CONFLICT (Question) DO NOTHING;
