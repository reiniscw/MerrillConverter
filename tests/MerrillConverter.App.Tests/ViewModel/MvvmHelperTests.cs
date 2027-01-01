using MerrillConverter.App.ViewModel;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

public class MvvmHelperTests
{
    [Fact]
    public void SetProperty_NewValue_SetsFieldAndReportsChange()
    {
        var model = new Model();
        var changed = new List<string?>();
        model.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        model.Name = "a";
        model.Name = "a";
        model.Name = "b";

        Assert.Equal("b", model.Name);
        Assert.Equal(["Name", "Name"], changed);
    }

    [Fact]
    public void RelayCommand_ExecutesOnlyWhenItCanExecute()
    {
        bool enabled = false;
        int count = 0;
        var command = new RelayCommand(() => count++, () => enabled);

        command.Execute(null);
        Assert.False(command.CanExecute(null));
        enabled = true;
        command.Execute(null);

        Assert.True(command.CanExecute(null));
        Assert.Equal(1, count);
    }

    [Fact]
    public void RelayCommand_PassesParameter()
    {
        object? received = null;
        var command = new RelayCommand(p => received = p, p => p is string);

        Assert.False(command.CanExecute(3));
        command.Execute("file");

        Assert.Equal("file", received);
    }

    [Fact]
    public void RelayCommand_WithoutCondition_CanAlwaysExecute()
    {
        Assert.True(new RelayCommand(() => { }).CanExecute(null));
    }

    [Fact]
    public void RelayCommand_RaiseCanExecuteChanged_RaisesEvent()
    {
        var command = new RelayCommand(() => { });
        object? sender = null;
        command.CanExecuteChanged += (s, _) => sender = s;

        command.RaiseCanExecuteChanged();

        Assert.Same(command, sender);
    }

    private sealed class Model : ObservableObject
    {
        private string _name = string.Empty;

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }
    }
}
