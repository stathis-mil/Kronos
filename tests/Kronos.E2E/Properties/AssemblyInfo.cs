using Xunit;

// Ένα FlaUI instance ανά run — αποφυγή δύο Kronos να τρέχουν ταυτόχρονα
[assembly: CollectionBehavior(DisableTestParallelization = true)]
