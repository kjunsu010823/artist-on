using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Account
{
    /// <summary>/api/v1/agency: name the agency once after the first login (FR-001, SCR-020).</summary>
    public static class AgencyApi
    {
        [Serializable] public sealed class Created { public long agencyId; public string name; public long currency; }
        [Serializable] public sealed class NameCheck { public string name; public bool available; public string code; public string message; }
        [Serializable] private sealed class CreateRequest { public string name; }

        /// <summary>Errors: NAME_LENGTH, NAME_CHARACTERS, NAME_BANNED, NAME_TAKEN, AGENCY_EXISTS (message is ready to show).</summary>
        public static IEnumerator Create(string name, Action<Created> ok, Action<ApiError> fail) =>
            ApiClient.Post("api/v1/agency", new CreateRequest { name = name }, ok, fail);

        public static IEnumerator CheckName(string name, Action<NameCheck> ok, Action<ApiError> fail) =>
            ApiClient.Get("api/v1/agency/name-check?name=" + Uri.EscapeDataString(name), ok, fail);
    }
}
