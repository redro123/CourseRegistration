# Requirements Baseline and Acceptance Traceability

## Scope
One course offering. Support enrollment, dropping, prerequisites, FIFO waitlisting and automatic promotion. This is a bounded service slice, not a complete registration product.

## Business rules and assumptions
- Enroll an eligible learner while capacity remains.
- If full, place an eligible learner on the waitlist.
- A duplicate request returns the learner's existing active enrollment or waitlist registration; it never creates a second active record.
- A learner can have at most one active registration (Enrolled or Waitlisted) per offering.
- A learner may submit a new request after their previous registration is Dropped; this creates a new registration history record.
- Recheck prerequisite eligibility at promotion time.
- If a waitlisted learner is ineligible, skip that learner for the current promotion attempt but retain their queue entry. Continue scanning FIFO order for the next eligible learner.
- Retained waitlisted learners are re-evaluated during future promotion attempts. Eligibility can change; the assessment does not distinguish temporary from permanent ineligibility.
- Dropping an enrolled learner and promoting a candidate are one serialized business operation.
- If no eligible waitlisted learner exists, leave the seat vacant. A later eligible enrollment may use it.
- A waitlisted learner cannot use the enrolled-learner drop operation; this request is rejected without changing the queue.
- Invalid identifiers, unknown offering/learner, prerequisite failures, and invalid/repeated drops return clear errors and do not change state.

## Acceptance criteria traceability

| Assessment criterion | Implementation | Automated evidence |
|---|---|---|
| 1. Capacity available + prerequisite satisfied | `RegistrationService.EnrollAsync` | `Enroll_WhenCapacityAvailable_EnrolsLearner` |
| 2. Full offering, waitlist once, duplicate requests | `EnrollAsync` idempotency check; repository active-registration check | `Enroll_WhenFull_AddsEligibleLearnerToWaitlist`, `DuplicateEnrollmentRequest_ReturnsExistingActiveRegistration`, `DuplicateWaitlistRequest_DoesNotCreateSecondQueueEntry` |
| 3. Drop and FIFO promotion | `DropAsync`, monotonic waitlist sequence | `Drop_PromotesEarliestEligibleLearnerInFifoOrder` |
| 4. Ineligible learner not enrolled/promoted; policy consistent | Enrollment prerequisite check; promotion eligibility re-check; skip-and-retain policy | `Enroll_IneligibleLearner_IsRejectedWithoutChangingState`, `Promotion_SkipsIneligibleLearnerButRetainsThemInWaitlist`, `Drop_WhenAllWaitlistedLearnersAreIneligible_LeavesSeatVacant`, `RetainedIneligibleLearner_IsReevaluatedOnLaterPromotionAttempt` |
| 5. Invalid requests and duplicate drops do not corrupt state | Positive ID validation; explicit enrolled-state check before mutation | `Enroll_InvalidIdentifiersAreRejected`, `Drop_InvalidIdentifiersAreRejected`, `Enroll_UnknownOfferingOrLearnerReturnsNotFound`, `Drop_UnknownOrAlreadyDroppedRegistration_IsRejectedWithoutStateChange`, `Drop_UnknownLearnerDoesNotChangeWaitlistOrCapacity`, `Drop_WaitlistedLearnerIsRejectedWithoutRemovingQueueEntry` |
| 6. Focused tests and concurrency | xUnit service tests; one process-wide service gate | `ConcurrentDifferentLearners_NeverExceedCapacity`, `ConcurrentDrops_PromoteDistinctWaitlistedLearnersWithoutOverbooking`, `ConcurrentDuplicateRequests_CreateOnlyOneActiveRegistration` plus all tests above |
| 7. AI use and verification record | See `AI-Engineering-Log.md` | Prompt and decision summaries are recorded; runtime verification remains pending because the .NET SDK was unavailable in the authoring environment |

## Invariants
- Enrolled count never exceeds offering capacity.
- Each learner has no more than one active registration per offering.
- Each active waitlist registration has one monotonically increasing sequence per offering.
- Only eligible learners can be enrolled or promoted.
- A successful promotion consumes exactly the seat opened by the drop.
- Dropped history is retained; re-enrollment creates a new registration ID.
