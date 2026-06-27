using System.Diagnostics;
using Kronos.Services;
using Xunit;

namespace Kronos.Tests
{
    /// <summary>
    /// Sanity tests για το tracing API. Οι Activities χωρίς listener είναι null,
    /// γι' αυτό στήνουμε ActivityListener ad-hoc.
    /// </summary>
    public class AppTelemetryTests
    {
        [Fact]
        public void StartActivity_WithListener_ReturnsActivity()
        {
            using var listener = new ActivityListener
            {
                ShouldListenTo = src => src.Name == AppTelemetry.ActivitySourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            };
            ActivitySource.AddActivityListener(listener);

            using var activity = AppTelemetry.StartActivity("Test.Op");

            Assert.NotNull(activity);
            Assert.Equal("Test.Op", activity!.OperationName);
        }

        [Fact]
        public void AddTag_NullActivity_DoesNotThrow()
        {
            AppTelemetry.AddTag(null, "k", "v");
        }

        [Fact]
        public void RecordException_NullActivity_DoesNotThrow()
        {
            AppTelemetry.RecordException(null, new System.Exception("x"));
        }

        [Fact]
        public void RecordException_SetsErrorTags()
        {
            using var listener = new ActivityListener
            {
                ShouldListenTo = src => src.Name == AppTelemetry.ActivitySourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            };
            ActivitySource.AddActivityListener(listener);

            using var activity = AppTelemetry.StartActivity("Test.Fail");
            Assert.NotNull(activity);
            AppTelemetry.RecordException(activity, new System.InvalidOperationException("boom"));

            Assert.Equal(ActivityStatusCode.Error, activity!.Status);
            Assert.Equal("boom", activity.GetTagItem("error.message"));
            Assert.Equal(typeof(System.InvalidOperationException).FullName, activity.GetTagItem("error.type"));
        }
    }
}
