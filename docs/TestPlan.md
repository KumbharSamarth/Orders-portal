# Orders Portal: QA Test Plan

| | |
|---|---|
| **Version** | 1.0 |
| **Tester** | |
| **Build / branch** | |
| **Date** | |

## 1. Scope

**In scope:** order list/search/paging, create and edit, workflow (verify, accession, cancel, archive), flag and notes, issues, documents, order details and audit trail, roles and permissions, digital order API.

**Out of scope:** performance and load, virus scanning, production hardening (HTTPS, rate limiting), browser compatibility beyond Chrome.

## 2. Environment

- API: `http://localhost:5081`, React: `http://localhost:5173`
- PostgreSQL in Docker (`orders-pg`), seeded with `seed.sql` (12 orders)
- Auth0 dev tenant with four test users:

| User | Role |
|---|---|
| admin@test | Admin |
| tech@test | Technician |
| viewer@test | Viewer |
| integration@test | Integration |

## 3. Entry and exit criteria

**Entry:** build passes, `dotnet test` green, database migrated and seeded, test users exist.

**Exit:** all High cases pass, no open Critical/High bugs, Medium failures documented with a decision.

## 4. Bug process

Log each bug in GitHub Issues with: title, test case ID, steps, expected vs actual, screenshot or API response, severity (Critical / High / Medium / Low), environment. Retest after the fix, then run the regression set (all High cases).

Severity guide: **Critical** = data loss or security hole; **High** = feature broken, no workaround; **Medium** = feature broken, workaround exists; **Low** = cosmetic.

## 5. Test cases

Result column: Pass / Fail / Blocked. Reset the seed data before a full run.

### A. Orders list, search, paging

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-01 | Log in as Admin, open Manual Orders | Only Pending manual orders listed, with total count | High | |
| TC-02 | Open Digital, Verified, Accessioned, Archived, Cancelled pages | Each shows only orders of that type/status | High | |
| TC-03 | Search `Smith`, press Enter | Only matching orders; paging resets to page 1 | High | |
| TC-04 | Search `ACN-2004` | Matching order shown | Medium | |
| TC-05 | Search text with symbols, e.g. `.*(` | No error; empty or matching results | Medium | |
| TC-06 | Change rows per page to 25, move to page 2 | Correct rows and count | Low | |
| TC-07 | Customize View: hide a column, refresh the page | Column hides immediately (resets on refresh) | Low | |
| TC-08 | Order with no collection date | Yellow "Not Provided" chip shown | Low | |

### B. Create and edit

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-09 | Create with all required fields | Order saved as Pending, appears in Manual Orders | High | |
| TC-10 | Leave Hospital Code empty, click Create | Form jumps to Provider tab, field shown in red | High | |
| TC-11 | Create with an existing accession number | Error shown, order not created | High | |
| TC-12 | Create with two files and one issue | Order details show both files and the issue | Medium | |
| TC-13 | Edit a Pending order, change last name, Save | Details page shows the new name, version incremented | High | |
| TC-14 | Open the same order in two tabs, save in both | Second save shows a conflict message | Medium | |
| TC-15 | Open an Accessioned order's details | No Edit button | Medium | |

### C. Workflow

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-16 | Verify a Pending order | Leaves Manual list, appears in Verified, history has an entry | High | |
| TC-17 | Accession a Verified order that has an accession number | Moves to Accessioned | High | |
| TC-18 | Accession a Verified order without a number, enter a unique one | Dialog opens, then moves to Accessioned | High | |
| TC-19 | Accession with a number that already exists | Alert "already exists", order stays Verified | High | |
| TC-20 | Cancel a Pending order with a reason | Moves to Cancelled; reason in status history | High | |
| TC-21 | Open the Cancel dialog, leave reason empty | Cancel Order button disabled | Medium | |
| TC-22 | Archive an Accessioned and a Cancelled order | Both move to Archived | Medium | |
| TC-23 | Two tabs: verify the same order in both | Second attempt fails with a clear message | Medium | |

### D. Flag, notes, issues, documents

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-24 | Click the flag icon twice | Turns red, then clears | Medium | |
| TC-25 | Add a note | Shows with author and time; icon turns blue | Medium | |
| TC-26 | Add an issue on the details page, then Resolve | Chip changes Open to Resolved | Medium | |
| TC-27 | Upload a PDF under 10 MB | Appears in list; file exists in `uploads/` | High | |
| TC-28 | Upload a `.txt` file | Rejected with a message | Medium | |
| TC-29 | Upload a file over 10 MB | "File is too large" message, no network error | Medium | |
| TC-30 | Download a document | File saves with its original name | Medium | |
| TC-31 | Delete a document | Removed from list and from disk | Medium | |

### E. Roles and security

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-32 | Log in as Viewer | No Create, Verify, Cancel, Archive, Edit, upload buttons; flag disabled | High | |
| TC-33 | As Viewer, `POST /api/orders/{id}/verify` | 403 | High | |
| TC-34 | Log in as Technician | Verify and Accession visible; no Cancel or Archive | High | |
| TC-35 | As Technician, `POST /api/orders/{id}/cancel` | 403 | High | |
| TC-36 | Call any API without a token | 401 | High | |
| TC-37 | Call the API with an expired or edited token | 401 | Medium | |
| TC-38 | Log in as Admin | All actions visible and working | High | |
| TC-39 | Request a document with a wrong order id | 404 | Medium | |

### F. Digital orders API

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-40 | POST a valid digital order as Admin/Integration | 201; order appears in Digital Orders as Pending | High | |
| TC-41 | POST the same `externalOrderId` twice | Second returns 409 | High | |
| TC-42 | POST without `lastName` | 400 with validation errors | High | |
| TC-43 | POST with a future `birthDate` | 400 "cannot be in the future" | Medium | |
| TC-44 | POST as Technician or Viewer | 403 | High | |
| TC-45 | POST with `"status": "Accessioned"` in the body | Ignored; order is Pending | High | |

### G. Details page and audit trail

| ID | Steps | Expected | Priority | Result |
|---|---|---|---|---|
| TC-46 | Click a row | Details page opens with all sections | Medium | |
| TC-47 | Click Verify or Flag on a row | Does not navigate away | Low | |
| TC-48 | Run verify, accession, archive on one order | Status history lists each step with user and time | High | |
| TC-49 | Click Back on the details page | Returns to the same list page | Low | |

## 6. Regression set

After every bug fix, rerun all **High** cases: TC-01 to 03, 09 to 11, 13, 16 to 20, 27, 32 to 36, 38, 40 to 42, 44, 45, 48.

## 7. Sign-off

| Name | Role | Date | Decision |
|---|---|---|---|
| | QA | | |
| | Dev lead | | |