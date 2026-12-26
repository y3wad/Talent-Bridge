# TalentBridge: standing rules

## Backend documentation rule

Any change to `backend/` (endpoints, entities, settings, limits, security behaviour, startup checks, background jobs) must update, in the same commit, every doc it affects:

- `Documentation/Architecture/DataBase_Archeticture/DATABASE_V2.md` (tables, columns, keys, relationships)
- `Documentation/Architecture/Software_Architecture/DOMAIN_MODEL_V2.md` (entities, enums, rules)
- `SEQUENCE_DIAGRAMS.md`, `FUNCTION_DIAGRAM.md`, `USE_CASE_DIAGRAM.md` in the same folder (flows, functions, actors)
- `Documentation/DECISIONS.md` (a new or changed decision, with an "as built" line)
- `backend/Readme.md` (settings, environment variables, run/deploy/backup steps)
- Swagger: endpoint summaries and example bodies
- `CHANGE_PLAN.md` and `Documentation/PROJECT_PLAN.md` (status)

If a change affects none of these, say so in the commit message.

Don't edit the `.docx` files. Add the affected sections to the running list in `CHANGE_PLAN.md` ("After the frontend phase: the Word documents") instead.
