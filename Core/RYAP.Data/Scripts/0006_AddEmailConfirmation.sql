-- A teller confirms their email address once, by a link emailed to them, before their jokes
-- reach the crew. Addresses already on file came in before this, so they count as confirmed.
ALTER TABLE Authors ADD COLUMN EmailConfirmedOn TEXT NULL;  -- ISO 8601, UTC

UPDATE Authors
SET EmailConfirmedOn = strftime('%Y-%m-%dT%H:%M:%SZ', 'now')
WHERE Email IS NOT NULL;
