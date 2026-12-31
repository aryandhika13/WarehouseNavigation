-- PostgreSQL 18 Migration: StorageBin MaxCapacity & LowCapacityThresholdPercent

ALTER TABLE "WareHouse".storage_bins
    ADD COLUMN IF NOT EXISTS max_capacity integer NOT NULL DEFAULT 100,
    ADD COLUMN IF NOT EXISTS low_capacity_threshold_percent integer NOT NULL DEFAULT 20;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_max_capacity_positive'
    ) THEN
        ALTER TABLE "WareHouse".storage_bins
            ADD CONSTRAINT ck_storage_bins_max_capacity_positive CHECK (max_capacity > 0);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'ck_storage_bins_low_capacity_threshold_range'
    ) THEN
        ALTER TABLE "WareHouse".storage_bins
            ADD CONSTRAINT ck_storage_bins_low_capacity_threshold_range
            CHECK (low_capacity_threshold_percent >= 1 AND low_capacity_threshold_percent <= 99);
    END IF;
END $$;

