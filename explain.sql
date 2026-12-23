-- Disposable, session-local dataset. PostgreSQL 17.
BEGIN;
CREATE TEMP TABLE bench AS
 SELECT n AS id, n%100 AS tenant, timestamp '2026-01-01' + n*interval '1 second' AS created
 FROM generate_series(1,100000) AS n;
ANALYZE bench;
EXPLAIN (ANALYZE, BUFFERS)
 SELECT * FROM bench WHERE tenant=5 ORDER BY created DESC,id DESC LIMIT 10;
CREATE INDEX ON bench (tenant,created DESC,id DESC);
ANALYZE bench;
EXPLAIN (ANALYZE, BUFFERS)
 SELECT * FROM bench WHERE tenant=5 ORDER BY created DESC,id DESC LIMIT 10;
ROLLBACK;
