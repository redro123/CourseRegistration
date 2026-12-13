# Course Registration API (.NET 8)

A bounded course enrollment, drop, and FIFO waitlist-promotion service implementing the acceptance criteria in `docs/Requirements-Baseline.md`.

## Prerequisites
- .NET 8 SDK

## Run
From the solution root:

```bash
dotnet restore
dotnet build
dotnet run --project src/CourseRegistration.Api
```

Use the localhost URL printed by ASP.NET Core (the port may vary).

## Seed data
- Offering `1`: CS101, capacity `2`
- Learners `101` Asha, `102` Bala, `103` Charan, `105` Eshan: eligible
- Learner `104` Divya: prerequisite not satisfied

## API
- `POST /api/offerings/{offeringId}/registrations` — body: `{"learnerId":101}`
- `DELETE /api/offerings/{offeringId}/registrations/{learnerId}` — drop an enrolled learner and evaluate FIFO promotion
- `GET /api/offerings/{offeringId}/capacity` — capacity, enrolled count and available seats
- `GET /api/offerings/{offeringId}/waitlist` — current waitlist ordered by FIFO position

Example:

```bash
curl -X POST http://localhost:5000/api/offerings/1/registrations \
  -H "Content-Type: application/json" \
  -d '{"learnerId":101}'
```

## Swagger UI and OpenAPI
The API uses **Swashbuckle.AspNetCore 6.6.2**, which is compatible with this .NET 8 project, to generate an OpenAPI 3 document from controller routes, request/response types, data annotations, and `ProducesResponseType` metadata.

When running in the Development environment:

- Swagger UI: `https://localhost:<https-port>/swagger`
- Generated OpenAPI JSON: `https://localhost:<https-port>/swagger/v1/swagger.json`

Use the HTTPS port printed by `dotnet run` or Visual Studio. For example, if the application reports `https://localhost:54230`, open `https://localhost:54230/swagger`.

Swagger is deliberately enabled only in Development. For a production deployment, expose API documentation only through an explicitly approved environment/configuration and security policy. The checked-in `docs/openapi.yaml` remains a reviewable contract snapshot; the runtime JSON is generated from the C# API metadata, so update and validate the snapshot when the API contract changes.

To validate the checked-in YAML snapshot with Redocly CLI (requires Node.js/npm):

```powershell
./scripts/validate-openapi.ps1
```

Alternatively, open `docs/openapi.yaml` in [Swagger Editor](https://editor.swagger.io/).

## Test

```bash
dotnet test
```

The xUnit suite covers available capacity, full capacity, duplicate enrolled and waitlist requests, prerequisite failure, FIFO promotion, skip-and-retain eligibility, no eligible promotion candidate, re-evaluation after eligibility changes, invalid IDs, unknown entities, waitlisted, unknown-learner and repeated drops with state-preservation checks, re-enrollment, and concurrent enrollment, duplicate requests, and simultaneous drops/promotions. Controller tests cover expected HTTP exception mappings and verify unexpected exceptions are allowed to reach global middleware.

## Business policy
An ineligible learner at the front of the waitlist is skipped for the current promotion attempt but retained in the queue. The next eligible learner is promoted. Retained learners are re-evaluated on later promotion attempts. If no eligible learner exists, the seat remains vacant.

## Dependency boundaries
The API depends on `IRegistrationApplicationService`. Application defines `IRegistrationRepository`; Infrastructure implements it. Interfaces are in `Application/Interfaces/`, result models are in `Application/Models/`.

## Limitations and follow-up risks
- In-memory state is lost on process restart.
- `SemaphoreSlim` protects operations only within this singleton service instance/process; it does not coordinate multiple application instances.
- The drop-plus-promotion sequence is serialized in memory, not protected by a durable database transaction or rollback log.
- Production persistence requires a relational transaction, capacity concurrency control, and unique constraints for active registrations and waitlist ordering.
- Seed data is for demonstration; there is no learner/offering administration API.
- No frontend, authentication, payments, catalog, multi-term registration, or deployment is included, consistent with the assessment scope.

## Verification honesty
The source and test suite were reviewed, but the build and tests have not been executed in the authoring environment because the .NET 8 SDK was unavailable. Run the commands above and retain the actual output as verification evidence before submission. See `docs/AI-Engineering-Log.md` for the AI-use record.


### Error handling

- `400`: invalid numeric identifiers or request validation failures.
- `404`: offering or learner does not exist.
- `409`: no active registration to drop, or the registration is not in a droppable state.
- `422`: learner does not satisfy the prerequisite.
- `500`: unexpected failures are handled centrally by ASP.NET Core Problem Details middleware; internal exception details are not returned to API clients.

Known application failures use specific exception types. Controllers translate only expected failures; unexpected exceptions flow to the global handler.
