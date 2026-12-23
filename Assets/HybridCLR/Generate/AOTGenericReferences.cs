using System.Collections.Generic;
public class AOTGenericReferences : UnityEngine.MonoBehaviour
{

    // {{ AOT assemblies
    public static readonly IReadOnlyList<string> PatchedAOTAssemblyList = new List<string>
    {
        "LoveChronicle.Bootstrap.dll",
        "System.Core.dll",
        "Unity.InputSystem.dll",
        "UnityEngine.AssetBundleModule.dll",
        "UnityEngine.CoreModule.dll",
        "UnityEngine.JSONSerializeModule.dll",
        "mscorlib.dll",
    };
    // }}

    // {{ constraint implement type
    // }} 

    // {{ AOT generic types
    // System.Action<System.ValueTuple<object,object,object,object>>
    // System.Action<int>
    // System.Action<object,object>
    // System.Action<object>
    // System.Action<ushort>
    // System.Collections.Generic.ArraySortHelper<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.ArraySortHelper<int>
    // System.Collections.Generic.ArraySortHelper<object>
    // System.Collections.Generic.ArraySortHelper<ushort>
    // System.Collections.Generic.Comparer<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.Comparer<int>
    // System.Collections.Generic.Comparer<object>
    // System.Collections.Generic.Comparer<ushort>
    // System.Collections.Generic.Dictionary.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.Enumerator<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection.Enumerator<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.Dictionary.KeyCollection<int,object>
    // System.Collections.Generic.Dictionary.KeyCollection<object,object>
    // System.Collections.Generic.Dictionary.KeyCollection<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection.Enumerator<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.Dictionary.ValueCollection<int,object>
    // System.Collections.Generic.Dictionary.ValueCollection<object,object>
    // System.Collections.Generic.Dictionary.ValueCollection<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.Dictionary<int,object>
    // System.Collections.Generic.Dictionary<object,object>
    // System.Collections.Generic.Dictionary<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.EqualityComparer<LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.EqualityComparer<System.Nullable<int>>
    // System.Collections.Generic.EqualityComparer<int>
    // System.Collections.Generic.EqualityComparer<object>
    // System.Collections.Generic.EqualityComparer<ushort>
    // System.Collections.Generic.HashSet.Enumerator<object>
    // System.Collections.Generic.HashSet<object>
    // System.Collections.Generic.HashSetEqualityComparer<object>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.ICollection<System.Collections.Generic.KeyValuePair<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>>
    // System.Collections.Generic.ICollection<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.ICollection<int>
    // System.Collections.Generic.ICollection<object>
    // System.Collections.Generic.ICollection<ushort>
    // System.Collections.Generic.IComparer<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.IComparer<int>
    // System.Collections.Generic.IComparer<object>
    // System.Collections.Generic.IComparer<ushort>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>>
    // System.Collections.Generic.IEnumerable<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.IEnumerable<int>
    // System.Collections.Generic.IEnumerable<object>
    // System.Collections.Generic.IEnumerable<ushort>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<int,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<object,object>>
    // System.Collections.Generic.IEnumerator<System.Collections.Generic.KeyValuePair<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>>
    // System.Collections.Generic.IEnumerator<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.IEnumerator<int>
    // System.Collections.Generic.IEnumerator<object>
    // System.Collections.Generic.IEnumerator<ushort>
    // System.Collections.Generic.IEqualityComparer<int>
    // System.Collections.Generic.IEqualityComparer<object>
    // System.Collections.Generic.IEqualityComparer<ushort>
    // System.Collections.Generic.IList<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.IList<int>
    // System.Collections.Generic.IList<object>
    // System.Collections.Generic.IList<ushort>
    // System.Collections.Generic.IReadOnlyCollection<object>
    // System.Collections.Generic.KeyValuePair<int,object>
    // System.Collections.Generic.KeyValuePair<object,object>
    // System.Collections.Generic.KeyValuePair<ushort,LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.List.Enumerator<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.List.Enumerator<int>
    // System.Collections.Generic.List.Enumerator<object>
    // System.Collections.Generic.List.Enumerator<ushort>
    // System.Collections.Generic.List<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.List<int>
    // System.Collections.Generic.List<object>
    // System.Collections.Generic.List<ushort>
    // System.Collections.Generic.ObjectComparer<System.ValueTuple<object,object,object,object>>
    // System.Collections.Generic.ObjectComparer<int>
    // System.Collections.Generic.ObjectComparer<object>
    // System.Collections.Generic.ObjectComparer<ushort>
    // System.Collections.Generic.ObjectEqualityComparer<LoveChronicle.Diary.DiaryTitleGraphic.Glyph>
    // System.Collections.Generic.ObjectEqualityComparer<System.Nullable<int>>
    // System.Collections.Generic.ObjectEqualityComparer<int>
    // System.Collections.Generic.ObjectEqualityComparer<object>
    // System.Collections.Generic.ObjectEqualityComparer<ushort>
    // System.Collections.ObjectModel.ReadOnlyCollection<System.ValueTuple<object,object,object,object>>
    // System.Collections.ObjectModel.ReadOnlyCollection<int>
    // System.Collections.ObjectModel.ReadOnlyCollection<object>
    // System.Collections.ObjectModel.ReadOnlyCollection<ushort>
    // System.Comparison<System.ValueTuple<object,object,object,object>>
    // System.Comparison<int>
    // System.Comparison<object>
    // System.Comparison<ushort>
    // System.Func<byte>
    // System.Func<int,byte>
    // System.Func<int,object>
    // System.Func<object,byte>
    // System.Func<object,int,object>
    // System.Func<object,int>
    // System.Func<object,object>
    // System.Func<ushort,byte>
    // System.Linq.Buffer<int>
    // System.Linq.Buffer<object>
    // System.Linq.Buffer<ushort>
    // System.Linq.Enumerable.<AppendIterator>d__61<object>
    // System.Linq.Enumerable.<ConcatIterator>d__59<object>
    // System.Linq.Enumerable.<DistinctIterator>d__68<object>
    // System.Linq.Enumerable.<ReverseIterator>d__79<int>
    // System.Linq.Enumerable.<ReverseIterator>d__79<object>
    // System.Linq.Enumerable.<SelectIterator>d__5<object,object>
    // System.Linq.Enumerable.<TakeIterator>d__25<object>
    // System.Linq.Enumerable.<TakeIterator>d__25<ushort>
    // System.Linq.Enumerable.Iterator<int>
    // System.Linq.Enumerable.Iterator<object>
    // System.Linq.Enumerable.Iterator<ushort>
    // System.Linq.Enumerable.WhereArrayIterator<object>
    // System.Linq.Enumerable.WhereArrayIterator<ushort>
    // System.Linq.Enumerable.WhereEnumerableIterator<object>
    // System.Linq.Enumerable.WhereEnumerableIterator<ushort>
    // System.Linq.Enumerable.WhereListIterator<object>
    // System.Linq.Enumerable.WhereListIterator<ushort>
    // System.Linq.Enumerable.WhereSelectArrayIterator<int,object>
    // System.Linq.Enumerable.WhereSelectArrayIterator<object,object>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<int,object>
    // System.Linq.Enumerable.WhereSelectEnumerableIterator<object,object>
    // System.Linq.Enumerable.WhereSelectListIterator<int,object>
    // System.Linq.Enumerable.WhereSelectListIterator<object,object>
    // System.Linq.EnumerableSorter<object,int>
    // System.Linq.EnumerableSorter<object,object>
    // System.Linq.EnumerableSorter<object>
    // System.Linq.GroupedEnumerable<object,object,object>
    // System.Linq.IdentityFunction.<>c<object>
    // System.Linq.IdentityFunction<object>
    // System.Linq.Lookup.<GetEnumerator>d__12<object,object>
    // System.Linq.Lookup.Grouping.<GetEnumerator>d__7<object,object>
    // System.Linq.Lookup.Grouping<object,object>
    // System.Linq.Lookup<object,object>
    // System.Linq.OrderedEnumerable.<GetEnumerator>d__1<object>
    // System.Linq.OrderedEnumerable<object,int>
    // System.Linq.OrderedEnumerable<object,object>
    // System.Linq.OrderedEnumerable<object>
    // System.Linq.Set<object>
    // System.Nullable<UnityEngine.Vector2>
    // System.Nullable<int>
    // System.Predicate<System.ValueTuple<object,object,object,object>>
    // System.Predicate<int>
    // System.Predicate<object>
    // System.Predicate<ushort>
    // System.ValueTuple<object,object,object,object>
    // UnityEngine.Events.InvokableCall<float>
    // UnityEngine.Events.InvokableCall<int>
    // UnityEngine.Events.InvokableCall<object>
    // UnityEngine.Events.UnityAction<UnityEngine.SceneManagement.Scene,int>
    // UnityEngine.Events.UnityAction<float>
    // UnityEngine.Events.UnityAction<int>
    // UnityEngine.Events.UnityAction<object>
    // UnityEngine.Events.UnityEvent<float>
    // UnityEngine.Events.UnityEvent<int>
    // UnityEngine.Events.UnityEvent<object>
    // UnityEngine.InputSystem.InputControl<UnityEngine.Vector3>
    // UnityEngine.InputSystem.InputProcessor<UnityEngine.Vector3>
    // UnityEngine.InputSystem.Utilities.InlinedArray<object>
    // }}

    public void RefMethods()
    {
        // object LoveChronicle.Loading.GameUpdateLoader.LoadAsset<object>(string)
        // LoveChronicle.Calendar.CalendarSlotMesh.MeshSource[] System.Array.Empty<LoveChronicle.Calendar.CalendarSlotMesh.MeshSource>()
        // float[] System.Array.Empty<float>()
        // object[] System.Array.Empty<object>()
        // ushort[] System.Array.Empty<ushort>()
        // object System.Array.Find<object>(object[],System.Predicate<object>)
        // object[] System.Array.FindAll<object>(object[],System.Predicate<object>)
        // int System.Array.FindIndex<object>(object[],System.Predicate<object>)
        // int System.Array.FindIndex<object>(object[],int,int,System.Predicate<object>)
        // int System.Array.IndexOf<System.Nullable<int>>(System.Nullable<int>[],System.Nullable<int>)
        // int System.Array.IndexOf<int>(int[],int)
        // int System.Array.IndexOf<object>(object[],object)
        // int System.Array.IndexOf<ushort>(ushort[],ushort)
        // int System.Array.IndexOfImpl<System.Nullable<int>>(System.Nullable<int>[],System.Nullable<int>,int,int)
        // int System.Array.IndexOfImpl<int>(int[],int,int,int)
        // int System.Array.IndexOfImpl<object>(object[],object,int,int)
        // int System.Array.IndexOfImpl<ushort>(ushort[],ushort,int,int)
        // System.Void System.Array.Resize<LoveChronicle.Calendar.CalendarSlotMesh.MeshSource>(LoveChronicle.Calendar.CalendarSlotMesh.MeshSource[]&,int)
        // System.Void System.Array.Resize<object>(object[]&,int)
        // bool System.Linq.Enumerable.Any<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Append<object>(System.Collections.Generic.IEnumerable<object>,object)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.AppendIterator<object>(System.Collections.Generic.IEnumerable<object>,object)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Concat<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.ConcatIterator<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEnumerable<object>)
        // bool System.Linq.Enumerable.Contains<object>(System.Collections.Generic.IEnumerable<object>,object)
        // bool System.Linq.Enumerable.Contains<object>(System.Collections.Generic.IEnumerable<object>,object,System.Collections.Generic.IEqualityComparer<object>)
        // int System.Linq.Enumerable.Count<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Distinct<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.DistinctIterator<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEqualityComparer<object>)
        // object System.Linq.Enumerable.First<object>(System.Collections.Generic.IEnumerable<object>)
        // object System.Linq.Enumerable.FirstOrDefault<object>(System.Collections.Generic.IEnumerable<object>)
        // object System.Linq.Enumerable.FirstOrDefault<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<System.Linq.IGrouping<object,object>> System.Linq.Enumerable.GroupBy<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderBy<object,int>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int>)
        // System.Linq.IOrderedEnumerable<object> System.Linq.Enumerable.OrderByDescending<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>,System.Collections.Generic.IComparer<object>)
        // System.Collections.Generic.IEnumerable<int> System.Linq.Enumerable.Reverse<int>(System.Collections.Generic.IEnumerable<int>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Reverse<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<int> System.Linq.Enumerable.ReverseIterator<int>(System.Collections.Generic.IEnumerable<int>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.ReverseIterator<object>(System.Collections.Generic.IEnumerable<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<int,object>(System.Collections.Generic.IEnumerable<int>,System.Func<int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Select<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.SelectIterator<object,object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Take<object>(System.Collections.Generic.IEnumerable<object>,int)
        // System.Collections.Generic.IEnumerable<ushort> System.Linq.Enumerable.Take<ushort>(System.Collections.Generic.IEnumerable<ushort>,int)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.TakeIterator<object>(System.Collections.Generic.IEnumerable<object>,int)
        // System.Collections.Generic.IEnumerable<ushort> System.Linq.Enumerable.TakeIterator<ushort>(System.Collections.Generic.IEnumerable<ushort>,int)
        // object[] System.Linq.Enumerable.ToArray<object>(System.Collections.Generic.IEnumerable<object>)
        // ushort[] System.Linq.Enumerable.ToArray<ushort>(System.Collections.Generic.IEnumerable<ushort>)
        // System.Collections.Generic.HashSet<object> System.Linq.Enumerable.ToHashSet<object>(System.Collections.Generic.IEnumerable<object>,System.Collections.Generic.IEqualityComparer<object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Where<object>(System.Collections.Generic.IEnumerable<object>,System.Func<object,bool>)
        // System.Collections.Generic.IEnumerable<ushort> System.Linq.Enumerable.Where<ushort>(System.Collections.Generic.IEnumerable<ushort>,System.Func<ushort,bool>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Iterator<int>.Select<object>(System.Func<int,object>)
        // System.Collections.Generic.IEnumerable<object> System.Linq.Enumerable.Iterator<object>.Select<object>(System.Func<object,object>)
        // object& System.Runtime.CompilerServices.Unsafe.As<object,object>(object&)
        // System.Void* System.Runtime.CompilerServices.Unsafe.AsPointer<object>(object&)
        // object UnityEngine.AssetBundle.LoadAsset<object>(string)
        // object UnityEngine.Component.GetComponent<object>()
        // object UnityEngine.Component.GetComponentInChildren<object>()
        // object UnityEngine.Component.GetComponentInChildren<object>(bool)
        // object UnityEngine.Component.GetComponentInParent<object>()
        // object[] UnityEngine.Component.GetComponentsInChildren<object>(bool)
        // object UnityEngine.GameObject.AddComponent<object>()
        // object UnityEngine.GameObject.GetComponent<object>()
        // object[] UnityEngine.GameObject.GetComponentsInChildren<object>(bool)
        // object UnityEngine.JsonUtility.FromJson<object>(string)
        // object UnityEngine.Object.FindFirstObjectByType<object>()
        // object[] UnityEngine.Object.FindObjectsByType<object>(UnityEngine.FindObjectsSortMode)
        // object UnityEngine.Object.Instantiate<object>(object)
        // object[] UnityEngine.Resources.ConvertObjects<object>(UnityEngine.Object[])
    }
}
