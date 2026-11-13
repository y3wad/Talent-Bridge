# TalentBridge Database Schema

TalentBridge links companies, universities and students through real-world challenges. Companies post challenges, students and teams submit solutions, evaluators score them, and strong results lead to rewards and job offers.

- **Database:** PostgreSQL
- **Access layer:** Entity Framework Core (Npgsql provider), code-first migrations in `backend/Migrations`
- **Naming:** tables and columns use `snake_case`; primary keys are named `id`

> This document describes the current design. If you change an entity or add a migration, update this file in the same commit.

## Entity relationship diagram

```mermaid
erDiagram
    ORGANIZATIONS ||--o{ REPRESENTATIVES : has
    ORGANIZATIONS ||--o{ EVALUATORS : has
    ORGANIZATIONS ||--o{ STUDENTS : has
    ORGANIZATIONS ||--o{ CHALLENGES : posts
    ORGANIZATIONS |o--o{ CHALLENGES : targeted_by
    ORGANIZATIONS |o--o{ TEAMS : represents
    ORGANIZATIONS ||--o{ JOB_OFFERS : makes
    STUDENTS ||--o{ TEAMS : created
    STUDENTS ||--o{ TEAM_MEMBERS : joins
    TEAMS ||--o{ TEAM_MEMBERS : includes
    STUDENTS ||--o{ JOB_OFFERS : receives
    CHALLENGES ||--o{ SUBMISSIONS : receives
    TEAMS ||--o{ SUBMISSIONS : submits
    SUBMISSIONS ||--o{ EVALUATIONS : gets
    EVALUATORS ||--o{ EVALUATIONS : writes
    SUBMISSIONS ||--o| REWARDS : earns

    ORGANIZATIONS {
        int id PK
        string name
        string type
        string city
        string email_domain
        datetime created_at
    }
    REPRESENTATIVES {
        int id PK
        int organization_id FK
        string name
        string email
    }
    EVALUATORS {
        int id PK
        int organization_id FK
        string name
        string email
    }
    STUDENTS {
        int id PK
        int organization_id FK
        string full_name
        string email
        string password_hash
        string phone_number
        string major
        string role
        datetime created_at
    }
    CHALLENGES {
        int id PK
        int company_id FK
        int target_university_id FK
        string title
        string description
        string visibility
        string status
        datetime deadline
    }
    TEAMS {
        int id PK
        int created_by FK
        int university_id FK
        string name
    }
    TEAM_MEMBERS {
        int team_id PK
        int student_id PK
        string member_role
    }
    SUBMISSIONS {
        int id PK
        int challenge_id FK
        int team_id FK
        string solution_url
        string status
        datetime submitted_at
    }
    EVALUATIONS {
        int id PK
        int submission_id FK
        int evaluator_id FK
        int score
        string feedback
    }
    REWARDS {
        int id PK
        int submission_id FK
        string reward_type
        decimal amount
    }
    JOB_OFFERS {
        int id PK
        int company_id FK
        int student_id FK
        string title
        string status
    }
```

## How the platform works

1. A **company** (an organization of type `company`) posts a **challenge**. It is either public or directed at one university (`target_university_id`).
2. **Students** form **teams** on the platform. A team of one is allowed, so solo and group work use the same tables.
3. A team sends a **submission** to a challenge.
4. **Evaluators** from the organizations score each submission through **evaluations**.
5. Strong submissions can earn a **reward**, and companies can send students a **job offer**.

## Tables

### organizations

Companies and universities. The `type` column tells them apart.

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| name | text | | Organization name |
| type | text | | `company` or `university` |
| city | text | | City where it is based |
| email_domain | text | | Email domain used to verify members (for example `example.edu.jo`) |
| created_at | timestamptz | | When the organization was registered |

### representatives

People who act on behalf of an organization.

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| organization_id | integer | FK → organizations.id | Organization represented |
| name | text | | Full name |
| email | text | | Organization email address |

### evaluators

People who score submissions.

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| organization_id | integer | FK → organizations.id | Organization the evaluator belongs to |
| name | text | | Full name |
| email | text | | Organization email address |

### students

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| organization_id | integer | FK → organizations.id | The student's university |
| full_name | text | | Full name |
| email | text | | University email (must match the organization's `email_domain`) |
| password_hash | text | | Hashed password. Never store plain text |
| phone_number | text | | Contact number |
| major | text | | Field of study |
| role | text | | Account role |
| created_at | timestamptz | | Account creation time |

### challenges

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| company_id | integer | FK → organizations.id | Company that posted the challenge |
| target_university_id | integer | FK → organizations.id, nullable | Set for university-directed challenges, empty for public ones |
| title | text | | Short title |
| description | text | | Full problem description |
| visibility | text | | `public` or `university` |
| status | text | | Lifecycle state of the challenge |
| deadline | timestamptz | | Submission deadline |

### teams

Teams are created and hosted on the platform itself.

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| created_by | integer | FK → students.id | Student who created the team (its leader) |
| university_id | integer | FK → organizations.id, nullable | Optional: university the team represents |
| name | text | | Team name |

### team_members

Join table between students and teams.

| Column | Type | Key | Description |
|---|---|---|---|
| team_id | integer | PK, FK → teams.id | Team |
| student_id | integer | PK, FK → students.id | Student |
| member_role | text | | Role inside the team (for example `leader`, `member`) |

### submissions

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| challenge_id | integer | FK → challenges.id | Challenge being answered |
| team_id | integer | FK → teams.id | Team that submitted |
| solution_url | text | | Link to the submitted solution |
| status | text | | Review state of the submission |
| submitted_at | timestamptz | | Submission time |

### evaluations

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| submission_id | integer | FK → submissions.id | Submission being scored |
| evaluator_id | integer | FK → evaluators.id | Who wrote the evaluation |
| score | integer | | Numeric score |
| feedback | text | | Written feedback |

### rewards

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| submission_id | integer | FK → submissions.id | Winning submission (at most one reward each) |
| reward_type | text | | Kind of reward |
| amount | numeric(10,2) | | Monetary value, if any |

### job_offers

| Column | Type | Key | Description |
|---|---|---|---|
| id | integer | PK | Unique identifier |
| company_id | integer | FK → organizations.id | Company making the offer |
| student_id | integer | FK → students.id | Student receiving the offer |
| title | text | | Position offered |
| status | text | | State of the offer |

## Relationships

| From | To | Cardinality | Meaning |
|---|---|---|---|
| organizations | representatives | 1 : many | An organization has many representatives |
| organizations | evaluators | 1 : many | An organization has many evaluators |
| organizations | students | 1 : many | A university has many students |
| organizations | challenges | 1 : many (`company_id`) | A company posts many challenges |
| organizations | challenges | 0..1 : many (`target_university_id`) | A challenge may target one university |
| organizations | teams | 0..1 : many (`university_id`) | A team may represent one university |
| organizations | job_offers | 1 : many | A company makes many offers |
| students | teams | 1 : many (`created_by`) | A student can create many teams |
| students | team_members | 1 : many | A student can join many teams |
| teams | team_members | 1 : many | A team has many members |
| students | job_offers | 1 : many | A student can receive many offers |
| challenges | submissions | 1 : many | A challenge receives many submissions |
| teams | submissions | 1 : many | A team can submit to many challenges |
| submissions | evaluations | 1 : many | A submission can have several evaluations |
| evaluators | evaluations | 1 : many | An evaluator writes many evaluations |
| submissions | rewards | 1 : 0..1 | A submission earns at most one reward |

## Design notes

- **Enumerated text columns** (`type`, `role`, `visibility`, `status`, `reward_type`, `member_role`) should be C# enums in the backend. EF Core can store them as text.
- **Passwords** are stored only as hashes (`password_hash`), never in plain text.
- **Cascade rules** should be chosen deliberately in the EF Core configuration. For example, deleting a team should not silently delete its submissions and evaluations.
- **Timestamps** use `timestamptz` and are stored in UTC.

## Working with the schema

The schema is created from the EF Core migrations in `backend/Migrations`.

```powershell
# Package Manager Console (Default project: backend)
Add-Migration <MigrationName>
Update-Database
```

Keep the connection string out of the repository. Use user secrets locally:

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=talentbridge;Username=postgres;Password=YOUR_PASSWORD"
  }
}
```
