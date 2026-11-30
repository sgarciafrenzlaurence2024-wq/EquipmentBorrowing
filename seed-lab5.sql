BEGIN;

TRUNCATE "Borrowings", "Equipment", "Students" RESTART IDENTITY CASCADE;

INSERT INTO "Students" ("StudentNumber", "NormalizedStudentNumber", "Name", "ContactInfo", "IsAllowedToBorrow") VALUES
  ('ST-100', 'ST-100', 'Ada Cruz', NULL, TRUE),    -- id 1
  ('ST-200', 'ST-200', 'Ben Diaz', NULL, FALSE),   -- id 2 (ineligible)
  ('ST-300', 'ST-300', 'Cara Lim', NULL, TRUE),    -- id 3
  ('ST-400', 'ST-400', 'Dani Ong', NULL, TRUE);    -- id 4

INSERT INTO "Equipment" ("Code", "NormalizedCode", "Name", "Description", "IsAvailable") VALUES
  ('EQ-001', 'EQ-001', 'Camera',     NULL, FALSE),  -- id 1
  ('EQ-002', 'EQ-002', 'Laptop',     NULL, TRUE),   -- id 2
  ('EQ-003', 'EQ-003', 'Projector',  NULL, TRUE),   -- id 3
  ('EQ-004', 'EQ-004', 'Tablet',     NULL, FALSE),  -- id 4
  ('EQ-005', 'EQ-005', 'Microphone', NULL, FALSE),  -- id 5
  ('EQ-006', 'EQ-006', 'Tripod',     NULL, TRUE),   -- id 6
  ('EQ-007', 'EQ-007', 'Speaker',    NULL, TRUE);   -- id 7

INSERT INTO "Borrowings" ("StudentId", "EquipmentId", "BorrowedDate", "ExpectedReturnDate", "ActualReturnDate", "Status") VALUES
  (1, 1, '2026-11-01 00:00:00+00', '2026-11-09 00:00:00+00', NULL,                      'Active'),
  (1, 3, '2026-11-02 00:00:00+00', '2026-11-12 00:00:00+00', '2026-11-08 00:00:00+00',  'Returned'),
  (3, 4, '2026-11-03 00:00:00+00', '2026-11-12 00:00:00+00', NULL,                      'Active'),
  (3, 5, '2026-11-03 00:00:00+00', '2026-11-12 00:00:00+00', NULL,                      'Active');

COMMIT;