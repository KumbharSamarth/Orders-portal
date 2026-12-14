const daysAgo = (n) => new Date(Date.now() - n * 86400000);

const mk = ({ acn, mrn, last, first, dob, gender, hosp, code, sample, type, status,
              flagged = false, collected = null, note = null, days }) => {
  const doc = {
    MedicalRefNumber: mrn,
    Patient: { LastName: last, FirstName: first, BirthDate: dob, Gender: gender },
    Provider: { HospitalCode: hosp },
    Payment: { Method: "Insurance" },
    Test: { TestCode: code, SampleType: sample, Priority: "Routine", Tests: [], Icd10Codes: [] },
    OrderType: type,
    Status: status,
    IsFlagged: flagged,
    OrderedDate: daysAgo(days),
    Version: 1,
    IsDeleted: false,
    CreatedBy: "seed",
    CreatedAt: daysAgo(days),
    Documents: [], Issues: [],
    Notes: note ? [{ _id: new ObjectId().toString(), Text: note, Author: "seed", CreatedAt: daysAgo(days) }] : [],
    StatusHistory: [{ Status: status, ChangedBy: "seed", ChangedAt: daysAgo(days) }],
  };
  if (acn) doc.AccessionNumber = acn;          // omit when empty (unique sparse index)
  if (collected) doc.CollectionDate = collected;
  return doc;
};

db.orders.insertMany([
  mk({ acn: "ACN-2001", mrn: "MRN-2001", last: "Smith",   first: "Emma",   dob: "1985-03-14", gender: "Female",  hosp: "BMGL", code: "1850", sample: "Blood",        type: "Manual",  status: "Pending",     collected: "2026-12-08", days: 5 }),
  mk({ acn: "ACN-2002", mrn: "MRN-2002", last: "Patel",   first: "Raj",    dob: "1992-07-21", gender: "Male",    hosp: "BMGL", code: "1550", sample: "Buccal Swab",  type: "Manual",  status: "Pending",     flagged: true, note: "Sample label unclear", days: 4 }),
  mk({ acn: "ACN-2003", mrn: "MRN-2003", last: "Garcia",  first: "Sofia",  dob: "2010-11-02", gender: "Female",  hosp: "TXCH", code: "1850", sample: "Saliva",       type: "Manual",  status: "Pending",     days: 4 }),
  mk({ acn: "ACN-2004", mrn: "MRN-2004", last: "Johnson", first: "Liam",   dob: "1978-01-30", gender: "Male",    hosp: "MAYO", code: "1650", sample: "Bone Marrow",  type: "Manual",  status: "Pending",     collected: "2026-12-09", days: 3 }),
  mk({ mrn: "MRN-2005",             last: "Nguyen",  first: "Linh",   dob: "1999-09-09", gender: "Female",  hosp: "BMGL", code: "1550", sample: "Blood",        type: "Manual",  status: "Pending",     days: 3 }),
  mk({ acn: "ACN-2006", mrn: "MRN-2006", last: "Brown",   first: "Noah",   dob: "2023-05-18", gender: "Male",    hosp: "CHOP", code: "2100", sample: "Cord Blood",   type: "Digital", status: "Pending",     days: 2 }),
  mk({ acn: "ACN-2007", mrn: "MRN-2007", last: "Davis",   first: "Olivia", dob: "1988-12-25", gender: "Female",  hosp: "MAYO", code: "1850", sample: "Tissue",       type: "Digital", status: "Verified",    collected: "2026-12-07", days: 6 }),
  mk({ acn: "ACN-2008", mrn: "MRN-2008", last: "Wilson",  first: "Ethan",  dob: "1965-06-05", gender: "Male",    hosp: "TXCH", code: "1650", sample: "DNA",          type: "Manual",  status: "Accessioned", collected: "2026-12-01", days: 12 }),
  mk({ acn: "ACN-2009", mrn: "MRN-2009", last: "Martinez",first: "Ava",    dob: "1995-04-17", gender: "Female",  hosp: "BMGL", code: "1550", sample: "Amniotic Fluid", type: "Manual", status: "Accessioned", collected: "2026-12-02", days: 11 }),
  mk({ acn: "ACN-2010", mrn: "MRN-2010", last: "Lee",     first: "Mason",  dob: "2001-08-23", gender: "Male",    hosp: "CHOP", code: "1850", sample: "Blood",        type: "Manual",  status: "Archived",    collected: "2026-11-20", days: 23 }),
  mk({ acn: "ACN-2011", mrn: "MRN-2011", last: "Taylor",  first: "Mia",    dob: "1990-02-11", gender: "Unknown", hosp: "MAYO", code: "2100", sample: "CVS",          type: "Digital", status: "Archived",    days: 30 }),
  mk({ acn: "ACN-2012", mrn: "MRN-2012", last: "Anderson",first: "James",  dob: "1972-10-29", gender: "Male",    hosp: "TXCH", code: "1550", sample: "Buccal Swab",  type: "Manual",  status: "Cancelled",   flagged: true, note: "Cancelled: duplicate order", days: 8 }),
]);

print("Total orders: " + db.orders.countDocuments());