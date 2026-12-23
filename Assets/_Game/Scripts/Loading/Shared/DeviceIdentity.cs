using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace LoveChronicle.Identity
{
    public static class DeviceIdentity
    {
        private const string FallbackIdentifierKey = "LoveChronicle.DeviceIdentity.FallbackId.v1";
        private const string AssignedProfileKey = "LoveChronicle.DeviceIdentity.AssignedProfile.v1";
        private const string ServerAuthorizedKey = "LoveChronicle.DeviceIdentity.ServerAuthorized.v1";

        private static bool _isInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => _isInitialized = false;

        public static string DeviceId { get; private set; }

        public static string ProfileId { get; private set; }

        public static bool IsServerAuthorized { get; private set; }

        public static bool CanOpenAdmin
        {
            get
            {
                Initialize();
#if UNITY_EDITOR
                return ProfileId == "admin";
#else
                return IsServerAuthorized && ProfileId == "admin";
#endif
            }
        }

        public static void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }

            DeviceId = BuildStableDeviceId();
            ProfileId = PlayerPrefs.GetString(AssignedProfileKey, DefaultProfileId());
            if (!IsValidProfile(ProfileId))
            {
                ProfileId = DefaultProfileId();
            }

            IsServerAuthorized = PlayerPrefs.GetInt(ServerAuthorizedKey, 0) == 1;
            _isInitialized = true;
        }

        public static void ApplyServerAccess(bool authorized, string assignedProfileId)
        {
            Initialize();
            IsServerAuthorized = authorized;
            PlayerPrefs.SetInt(ServerAuthorizedKey, authorized ? 1 : 0);

            if (!authorized || !IsValidProfile(assignedProfileId))
            {
                PlayerPrefs.Save();
                return;
            }

            ProfileId = assignedProfileId.Trim().ToLowerInvariant();
            PlayerPrefs.SetString(AssignedProfileKey, ProfileId);
            PlayerPrefs.Save();
        }

        private static string BuildStableDeviceId()
        {
            var sourceIdentifier = SystemInfo.deviceUniqueIdentifier;
            if (string.IsNullOrWhiteSpace(sourceIdentifier) ||
                string.Equals(sourceIdentifier, SystemInfo.unsupportedIdentifier, StringComparison.OrdinalIgnoreCase))
            {
                sourceIdentifier = PlayerPrefs.GetString(FallbackIdentifierKey, string.Empty);
                if (string.IsNullOrWhiteSpace(sourceIdentifier))
                {
                    sourceIdentifier = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(FallbackIdentifierKey, sourceIdentifier);
                    PlayerPrefs.Save();
                }
            }

            using (var sha256 = SHA256.Create())
            {
                var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(sourceIdentifier));
                var builder = new StringBuilder(39);
                builder.Append("device_");
                for (var index = 0; index < 16; index++)
                {
                    builder.Append(hash[index].ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private static string DefaultProfileId()
        {
#if UNITY_EDITOR
            return "admin";
#else
            return "wife";
#endif
        }

        private static bool IsValidProfile(string value)
        {
            return string.Equals(value, "wife", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "admin", StringComparison.OrdinalIgnoreCase);
        }
    }
}
