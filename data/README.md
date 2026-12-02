# Real gear list

Copy `equipment.csv.example` to `equipment.csv` and `members.csv.example` to `members.csv`,
then replace the rows with the station's real equipment and people. On first start with an
empty database the API loads these files; without them it loads a small demo data set.

- Category: Microphone, Mixer, Cable, Headphones, TransmitterAccessory, Other
- Role: Member, ShowHost, SeniorCoordinator, EditorInChief
- Values must not contain commas. Rows with an unknown category or role are skipped.
- Loading only happens when the Equipment table is empty. To reload, drop the database
  (`docker compose down -v`, or delete `patchbay.db` for SQLite).
