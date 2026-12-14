using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace GitCodeSearch.Utilities;

public static class TaskExtensions
{
    public static void WaitAndDispatch(this Task task)
    {
        var frame = new DispatcherFrame();
        Exception? exception = null;
        task.ContinueWith(task =>
        {
            // the task wraps the error of the action, which is the one to show
            exception = task.Exception is { } aggregate ? ErrorReporter.Unwrap(aggregate) : null;
            frame.Continue = false;
        });

        Dispatcher.PushFrame(frame);

        if (exception != null)
        {
            ExceptionDispatchInfo.Throw(exception);
        }
    }
}
