using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubRecruitment.Application.Services;
using ClubRecruitment.Domain.Entities.Bookings;
using ClubRecruitment.Domain.Entities.EmailDeliveries;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.IntegrationTests;

/// <summary>T14 (book a slot, last-seat race) and T15 (change slot atomically, history, idempotency).</summary>
public sealed class BookingApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Book_InvitedApplicant_GetsTheSeat_StatusShowsIt_AndEmail4IsSent()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync(capacity: 2);

        var before = await flow.MyApplicationAsync(applicant);
        var slots = await (await flow.PublicAsync(applicant, HttpMethod.Get, "/api/public/my-application/slots"))
            .Content.ReadFromJsonAsync<JsonElement>();
        var response = await flow.BookAsync(applicant, slotId);
        var after = await flow.MyApplicationAsync(applicant);

        Assert.Equal("INTERVIEW_INVITED", before.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, before.GetProperty("bookingDeadline").ValueKind);
        Assert.True(slots.GetProperty("canBook").GetBoolean());
        var listed = Assert.Single(slots.GetProperty("slots").EnumerateArray());
        Assert.Equal(2, listed.GetProperty("remainingSeats").GetInt32());
        Assert.False(listed.TryGetProperty("meetUrl", out _));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(slotId, body.GetProperty("booking").GetProperty("slotId").GetGuid());
        Assert.Equal("INTERVIEW_BOOKED", after.GetProperty("status").GetString());
        Assert.Equal(slotId, after.GetProperty("booking").GetProperty("slotId").GetGuid());
        var mail = Assert.Single(flow.Emails.Sent, m => m.To == applicant.Email && m.Type == EmailType.BookingConfirmed);
        Assert.Equal(applicant.Id, mail.ApplicationId);
        Assert.Contains("A101", mail.HtmlBody);
    }

    [Fact]
    public async Task Book_NotInvited_IsForbidden_ForUnpublishedPassAndForFail()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var waiting = await flow.ApplyAsync();
        await flow.ScreenAsync(waiting.Id, "PASS");
        var slotId = await flow.SlotAsync();

        var unpublished = await flow.BookAsync(waiting, slotId);
        await FoundationTests.AssertErrorAsync(unpublished, HttpStatusCode.Forbidden, BookingService.NotInvited);

        var failed = await flow.ApplyAsync();
        await flow.ScreenAsync(failed.Id, "FAIL");
        await flow.PublishScreeningAsync();
        await FoundationTests.AssertErrorAsync(await flow.BookAsync(failed, slotId), HttpStatusCode.Forbidden,
            BookingService.NotInvited);
        Assert.Equal("SCREENING_FAILED", (await flow.MyApplicationAsync(failed)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Book_LastSeatInParallel_ExactlyOneWins_OthersGetSlotFull()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicants = new List<Applicant>();
        for (var i = 0; i < 6; i++)
        {
            applicants.Add(await flow.InvitedAsync());
        }

        // Several rounds, a fresh one-seat slot each, so a missing lock would lose the race reliably.
        for (var round = 0; round < 3; round++)
        {
            var slotId = await flow.SlotAsync(capacity: 1, hour: 8 + round);
            var contenders = applicants.Skip(round * 2).Take(2).ToList();
            var responses = await Task.WhenAll(contenders.Select(a => flow.BookAsync(a, slotId)));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            foreach (var loser in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
            {
                await FoundationTests.AssertErrorAsync(loser, HttpStatusCode.Conflict, BookingService.SlotFull);
            }

            Assert.Equal(1, await flow.QueryAsync(db => db.InterviewBookings.CountAsync(b =>
                b.SlotId == slotId && b.Status == BookingStatus.Active)));
        }
    }

    [Fact]
    public async Task Book_ManyApplicantsForFewSeats_NeverOverbooks()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicants = new List<Applicant>();
        for (var i = 0; i < 8; i++)
        {
            applicants.Add(await flow.InvitedAsync());
        }

        var slotId = await flow.SlotAsync(capacity: 3);
        var responses = await Task.WhenAll(applicants.Select(a => flow.BookAsync(a, slotId)));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Book_SameKeyAgainOrInParallel_ReplaysOneBooking_OtherKeyIsAlreadyBooked()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync();
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => flow.BookAsync(applicant, slotId, key)));
        var again = await flow.BookAsync(applicant, slotId, key);
        var otherKey = await flow.BookAsync(applicant, slotId);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.True((await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replayed").GetBoolean());
        await FoundationTests.AssertErrorAsync(otherKey, HttpStatusCode.Conflict, BookingService.AlreadyBooked);
        Assert.Equal(1, await flow.QueryAsync(db => db.InterviewBookings.CountAsync(b => b.ApplicationId == applicant.Id)));
        Assert.Single(flow.Emails.Sent, m => m.To == applicant.Email && m.Type == EmailType.BookingConfirmed);
    }

    [Fact]
    public async Task Book_AfterTheDeadline_OrCancelledSlot_IsRefused()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var late = await flow.InvitedAsync();
        var onTime = await flow.InvitedAsync();
        var cancelled = await flow.SlotAsync();
        Assert.Equal(HttpStatusCode.NoContent,
            (await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/slots/{cancelled}/cancel")).StatusCode);
        await flow.ExecuteAsync($"""
            UPDATE "InterviewInvitations" SET "BookingDeadline" = now() - interval '1 minute', "CreatedAt" = now() - interval '1 day'
             WHERE "ApplicationId" = {late.Id}
            """);
        var open = await flow.SlotAsync();

        await FoundationTests.AssertErrorAsync(await flow.BookAsync(late, open), HttpStatusCode.Conflict,
            BookingService.DeadlinePassed);
        await FoundationTests.AssertErrorAsync(await flow.BookAsync(onTime, cancelled), HttpStatusCode.Conflict,
            BookingService.SlotUnavailable);
        await FoundationTests.AssertErrorAsync(await flow.BookAsync(onTime, Guid.NewGuid()), HttpStatusCode.NotFound,
            "SLOT_NOT_FOUND");
    }

    [Fact]
    public async Task Change_MovesTheSeat_RecordsHistory_SendsEmail_AndReplaysTheSameKey()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var first = await flow.SlotAsync(capacity: 1);
        var second = await flow.SlotAsync(capacity: 1, hour: 14);
        await flow.BookedAsync(applicant, first);
        var key = Guid.NewGuid().ToString();

        var changed = await flow.ChangeAsync(applicant, second, key);
        var replay = await flow.ChangeAsync(applicant, second, key);
        var history = await flow.JsonAsync(flow.Manager, $"/api/applications/{applicant.Id}/booking-history");

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(second, (await flow.MyApplicationAsync(applicant)).GetProperty("booking").GetProperty("slotId").GetGuid());
        var rows = history.EnumerateArray().ToList();
        Assert.Equal(["BOOKED", "CHANGED"], rows.Select(r => r.GetProperty("action").GetString()));
        Assert.Equal(first, rows[1].GetProperty("oldSlotId").GetGuid());
        Assert.Equal(second, rows[1].GetProperty("newSlotId").GetGuid());
        Assert.Equal("APPLICANT", rows[1].GetProperty("actor").GetString());
        Assert.Equal(2, flow.Emails.Sent.Count(m => m.To == applicant.Email && m.Type == EmailType.BookingConfirmed));

        // The old seat is free again; the bookings table keeps both rows (no hard delete).
        var other = await flow.InvitedAsync();
        await flow.BookedAsync(other, first);
        Assert.Equal(2, await flow.QueryAsync(db => db.InterviewBookings.CountAsync(b => b.ApplicationId == applicant.Id)));
    }

    [Fact]
    public async Task Change_SameKeyInParallel_ReplaysOneChange()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var first = await flow.SlotAsync(capacity: 1);
        // One seat: the first request takes it, so a parallel same-key request must replay, not answer SLOT_FULL.
        var second = await flow.SlotAsync(capacity: 1, hour: 14);
        await flow.BookedAsync(applicant, first);
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => flow.ChangeAsync(applicant, second, key)));

        foreach (var response in responses)
        {
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(second, (await flow.MyApplicationAsync(applicant)).GetProperty("booking").GetProperty("slotId").GetGuid());
        Assert.Equal(1, await flow.QueryAsync(db =>
            db.BookingHistories.CountAsync(h => h.ApplicationId == applicant.Id && h.Action == BookingAction.Changed)));
        Assert.Equal(2, flow.Emails.Sent.Count(m => m.To == applicant.Email && m.Type == EmailType.BookingConfirmed));
    }

    [Fact]
    public async Task Change_ToAFullSlot_KeepsTheOriginalBooking()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var holder = await flow.InvitedAsync();
        var mine = await flow.SlotAsync(capacity: 1);
        var full = await flow.SlotAsync(capacity: 1, hour: 15);
        await flow.BookedAsync(applicant, mine);
        await flow.BookedAsync(holder, full);

        var response = await flow.ChangeAsync(applicant, full);
        var same = await flow.ChangeAsync(applicant, mine);

        await FoundationTests.AssertErrorAsync(response, HttpStatusCode.Conflict, BookingService.SlotFull);
        await FoundationTests.AssertErrorAsync(same, HttpStatusCode.Conflict, BookingService.SameSlot);
        Assert.Equal(mine, (await flow.MyApplicationAsync(applicant)).GetProperty("booking").GetProperty("slotId").GetGuid());
    }

    [Fact]
    public async Task Change_WithoutBooking_IsAConflict_ReusingAKeyForAnotherSlot_IsRefused()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var a = await flow.SlotAsync();
        var b = await flow.SlotAsync(hour: 16);
        var key = Guid.NewGuid().ToString();

        await FoundationTests.AssertErrorAsync(await flow.ChangeAsync(applicant, a), HttpStatusCode.Conflict,
            BookingService.NoActiveBooking);
        Assert.Equal(HttpStatusCode.OK, (await flow.BookAsync(applicant, a, key)).StatusCode);
        await FoundationTests.AssertErrorAsync(await flow.BookAsync(applicant, b, key), HttpStatusCode.Conflict,
            BookingService.IdempotencyKeyReused);
    }

    [Fact]
    public async Task CancellingASlot_CancelsItsBookings_ApplicantCanBookAgain_CapacityCannotDropBelowBookings()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var other = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync(capacity: 3);
        await flow.BookedAsync(applicant, slotId);
        await flow.BookedAsync(other, slotId);

        var start = DateTime.UtcNow.Date.AddDays(3).AddHours(9);
        var shrink = await flow.SendAsync(flow.Manager, HttpMethod.Put, $"/api/slots/{slotId}", new
        {
            startAt = start, endAt = start.AddHours(1), capacity = 1, mode = "IN_PERSON", location = "Phòng A101"
        });
        await FoundationTests.AssertErrorAsync(shrink, HttpStatusCode.Conflict, "SLOT_CAPACITY_BELOW_BOOKINGS");

        Assert.Equal(HttpStatusCode.NoContent,
            (await flow.SendAsync(flow.Manager, HttpMethod.Post, $"/api/slots/{slotId}/cancel")).StatusCode);
        var status = await flow.MyApplicationAsync(applicant);
        var history = await flow.JsonAsync(flow.Manager, $"/api/applications/{applicant.Id}/booking-history");

        Assert.Equal("INTERVIEW_INVITED", status.GetProperty("status").GetString());
        Assert.Equal("CANCELLED", history.EnumerateArray().Last().GetProperty("action").GetString());
        Assert.Equal(flow.ManagerEmail, history.EnumerateArray().Last().GetProperty("actor").GetString());
        await flow.BookedAsync(applicant, await flow.SlotAsync(hour: 17));
    }

    [Fact]
    public async Task BookingHistory_IsStaffOnly_InterviewerOnlyForTheirSlot()
    {
        var flow = await RecruitmentFlow.StartAsync(factory);
        var applicant = await flow.InvitedAsync();
        var slotId = await flow.SlotAsync();
        await flow.BookedAsync(applicant, slotId);
        var (assigned, _, assignedPermission) = await flow.GrantAsync("INTERVIEWER");
        var (outsider, _, _) = await flow.GrantAsync("INTERVIEWER");
        await flow.AssignAsync(slotId, assignedPermission);

        var anonymous = await flow.Client.GetAsync($"/api/applications/{applicant.Id}/booking-history");
        var forbidden = await flow.SendAsync(outsider, HttpMethod.Get, $"/api/applications/{applicant.Id}/booking-history");
        var allowed = await flow.SendAsync(assigned, HttpMethod.Get, $"/api/applications/{applicant.Id}/booking-history");

        await FoundationTests.AssertErrorAsync(anonymous, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await FoundationTests.AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "APPLICATION_FORBIDDEN");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
}
