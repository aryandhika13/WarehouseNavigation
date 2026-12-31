-- PostgreSQL 18 Migration: Multi-Slot StorageBin (bay_span & level_span)
-- Mencegah tumpang tindih slot Bay x Level aktif pada rak yang sama menggunakan GiST Exclusion Constraint.

CREATE EXTENSION IF NOT EXISTS btree_gist;

ALTER TABLE "WareHouse".storage_bins
    ADD COLUMN IF NOT EXISTS bay_span integer NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS level_span integer NOT NULL DEFAULT 1;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_bay_span_positive'
    ) THEN
        ALTER TABLE "WareHouse".storage_bins
            ADD CONSTRAINT ck_storage_bins_bay_span_positive CHECK (bay_span > 0);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_level_span_positive'
    ) THEN
        ALTER TABLE "WareHouse".storage_bins
            ADD CONSTRAINT ck_storage_bins_level_span_positive CHECK (level_span > 0);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ex_storage_bins_no_overlap'
    ) THEN
        ALTER TABLE "WareHouse".storage_bins
            ADD CONSTRAINT ex_storage_bins_no_overlap
            EXCLUDE USING GIST (
                rack_id WITH =,
                int4range(bay_number, bay_number + bay_span) WITH &&,
                int4range(level_number, level_number + level_span) WITH &&
            )
            WHERE (is_active = TRUE);
    END IF;
END $$;
