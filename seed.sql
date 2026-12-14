DO $$
DECLARE
  r record; pid uuid; prid uuid; oid uuid; ts timestamptz;
BEGIN
  FOR r IN
    SELECT * FROM (VALUES
      ('ACN-2001','MRN-2001','Smith',   'Emma',   '1985-03-14','Female', 'BMGL','1850','Blood',          'Manual', 'Pending',     false,'2026-12-08',NULL::text,5),
      ('ACN-2002','MRN-2002','Patel',   'Raj',    '1992-07-21','Male',   'BMGL','1550','Buccal Swab',    'Manual', 'Pending',     true, NULL,        'Sample label unclear',4),
      ('ACN-2003','MRN-2003','Garcia',  'Sofia',  '2010-11-02','Female', 'TXCH','1850','Saliva',         'Manual', 'Pending',     false,NULL,        NULL,4),
      ('ACN-2004','MRN-2004','Johnson', 'Liam',   '1978-01-30','Male',   'MAYO','1650','Bone Marrow',    'Manual', 'Pending',     false,'2026-12-09',NULL,3),
      (NULL,      'MRN-2005','Nguyen',  'Linh',   '1999-09-09','Female', 'BMGL','1550','Blood',          'Manual', 'Pending',     false,NULL,        NULL,3),
      ('ACN-2006','MRN-2006','Brown',   'Noah',   '2023-05-18','Male',   'CHOP','2100','Cord Blood',     'Digital','Pending',     false,NULL,        NULL,2),
      ('ACN-2007','MRN-2007','Davis',   'Olivia', '1988-12-25','Female', 'MAYO','1850','Tissue',         'Digital','Verified',    false,'2026-12-07',NULL,6),
      ('ACN-2008','MRN-2008','Wilson',  'Ethan',  '1965-06-05','Male',   'TXCH','1650','DNA',            'Manual', 'Accessioned', false,'2026-12-01',NULL,12),
      ('ACN-2009','MRN-2009','Martinez','Ava',    '1995-04-17','Female', 'BMGL','1550','Amniotic Fluid', 'Manual', 'Accessioned', false,'2026-12-02',NULL,11),
      ('ACN-2010','MRN-2010','Lee',     'Mason',  '2001-08-23','Male',   'CHOP','1850','Blood',          'Manual', 'Archived',    false,'2026-11-20',NULL,23),
      ('ACN-2011','MRN-2011','Taylor',  'Mia',    '1990-02-11','Unknown','MAYO','2100','CVS',            'Digital','Archived',    false,NULL,        NULL,30),
      ('ACN-2012','MRN-2012','Anderson','James',  '1972-10-29','Male',   'TXCH','1550','Buccal Swab',    'Manual', 'Cancelled',   true, NULL,        'Cancelled: duplicate order',8)
    ) AS t(acn,mrn,lname,fname,dob,gender,hosp,code,sample,otype,status,flagged,collected,note,days)
  LOOP
    ts  := now() - (r.days || ' days')::interval;
    pid := gen_random_uuid();
    oid := gen_random_uuid();

    INSERT INTO patients ("Id","LastName","FirstName","BirthDate","Gender")
    VALUES (pid, r.lname, r.fname, r.dob::date, r.gender);

    -- reuse provider if hospital code already exists
    SELECT "Id" INTO prid FROM providers WHERE "HospitalCode" = r.hosp LIMIT 1;
    IF prid IS NULL THEN
      prid := gen_random_uuid();
      INSERT INTO providers ("Id","HospitalCode") VALUES (prid, r.hosp);
    END IF;

    INSERT INTO orders ("Id","AccessionNumber","MedicalRefNumber","PatientId","ProviderId",
        "OrderType","Status","IsFlagged","FlaggedBy","CollectionDate","OrderedDate",
        "Version","IsDeleted","CreatedBy","CreatedAt")
    VALUES (oid, r.acn, r.mrn, pid, prid, r.otype, r.status, r.flagged,
        CASE WHEN r.flagged THEN 'seed' END, r.collected::date, ts, 1, false, 'seed', ts);

    INSERT INTO order_payments ("OrderId","Method") VALUES (oid,'Insurance');
    INSERT INTO order_tests ("OrderId","TestCode","SampleType","Priority")
    VALUES (oid, r.code, r.sample, 'Routine');
    INSERT INTO order_consents ("OrderId","Obtained") VALUES (oid, false);

    INSERT INTO order_status_history ("Id","OrderId","Status","ChangedBy","ChangedAt")
    VALUES (gen_random_uuid(), oid, 'Pending', 'seed', ts);
    IF r.status <> 'Pending' THEN
      INSERT INTO order_status_history ("Id","OrderId","Status","ChangedBy","ChangedAt")
      VALUES (gen_random_uuid(), oid, r.status, 'seed', ts + interval '1 hour');
    END IF;

    IF r.note IS NOT NULL THEN
      INSERT INTO order_notes ("Id","OrderId","Text","Author","CreatedAt")
      VALUES (gen_random_uuid(), oid, r.note, 'seed', ts);
    END IF;
  END LOOP;
END $$;

SELECT "Status", count(*) FROM orders GROUP BY "Status";