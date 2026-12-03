using System.Windows.Input;
namespace CircuitEditor.App.Interaction;
public static class ShortcutCatalog
{
    public static IReadOnlyList<ShortcutBinding> Bindings {get;} = Build();
    private static IReadOnlyList<ShortcutBinding> Build()
    {
        var list=new List<ShortcutBinding>();
        void Add(string id,Key key,ModifierKeys mods,string keys,string group,string description,bool canvas=false,bool text=false,
            bool outsideCode=false,bool spatial=false,string? context=null)=>
            list.Add(new(id,key,mods,keys,group,description,canvas,text,OutsideCode:outsideCode,SpatialOnly:spatial,Context:context));
        void Code(string id,Key key,ModifierKeys mods,string keys,string description,bool editorOnly=false)=>
            list.Add(new(id,key,mods,keys,"Код",description,CodeOnly:true,EditorOnly:editorOnly));
        const ModifierKeys Ctrl=ModifierKeys.Control,Shift=ModifierKeys.Shift,Alt=ModifierKeys.Alt;
        Add("Help",Key.F1,0,"F1","Справка","Список горячих клавиш",text:true);
        Add("Search",Key.F,Ctrl,"Ctrl+F","Навигация","Поиск компонента в палитре",text:true,outsideCode:true);
        Add("Documentation",Key.F1,Shift,"Shift+F1","Справка","Открыть документацию");
        Add("New",Key.N,Ctrl,"Ctrl+N","Проект","Создать проект",text:true);
        Add("Open",Key.O,Ctrl,"Ctrl+O","Проект","Открыть проект",text:true);
        Add("Save",Key.S,Ctrl,"Ctrl+S","Проект","Сохранить",text:true);
        Add("SaveAs",Key.S,Ctrl|Shift,"Ctrl+Shift+S","Проект","Сохранить как…",text:true);
        Add("Undo",Key.Z,Ctrl,"Ctrl+Z","Правка","Отменить действие");
        Add("Redo",Key.Y,Ctrl,"Ctrl+Y","Правка","Повторить действие");
        Add("Redo",Key.Z,Ctrl|Shift,"Ctrl+Shift+Z","Правка","Повторить действие");
        Add("Cut",Key.X,Ctrl,"Ctrl+X","Правка","Вырезать выбранные компоненты",true);
        Add("Copy",Key.C,Ctrl,"Ctrl+C","Правка","Копировать выбранные компоненты");
        Add("Paste",Key.V,Ctrl,"Ctrl+V","Правка","Вставить копию вне макетной платы");
        Add("Duplicate",Key.D,Ctrl,"Ctrl+D","Правка","Дублировать выбранные компоненты",true);
        Add("SelectAll",Key.A,Ctrl,"Ctrl+A","Холст","Выделить все компоненты",true);
        Add("Rotate",Key.R,0,"R","Холст","Повернуть компонент или выбранную breadboard",true);
        Add("Delete",Key.Delete,0,"Del","Холст","Удалить выбранные компоненты или перемычку",true);
        Add("Cancel",Key.Escape,0,"Esc","Холст","Отменить жест / выйти из прокладки проводов",true);
        Add("Select",Key.V,0,"V","Холст","Вернуться к выбору и перемещению",true);
        const string layoutAndScene = "В «Макете» и 3D";
        Add("Wire",Key.W,0,"W","Холст","Включить или выключить инструмент «Провод»",true);
        Add("Note",Key.T,0,"T","Холст","Добавить текстовую подпись",true,context:layoutAndScene);
        Add("Measure",Key.M,0,"M","Холст","Включить или выключить линейку",true,context:layoutAndScene);
        Add("WireLabels",Key.L,0,"L","Холст","Переключить подписи контактов в макете и подробности подсказок в 3D",true,context:layoutAndScene);
        Add("Grid",Key.G,0,"G","Холст","Показать или скрыть сетку",true,context:layoutAndScene);
        Add("InspectNet",Key.I,0,"I","Холст","Включить или выключить подсветку узла",true,context:layoutAndScene);
        Add("FocusSelection",Key.F,0,"F","Холст","Приблизить выделенные детали",true,context:layoutAndScene);
        Add("Reset",Key.D0,0,"0","Вид","Вернуть начальный вид холста или камеры",true);
        Add("Fit",Key.Home,0,"Home","Вид","Показать весь макет или схему",true);
        Add("SceneTop",Key.D1,Alt,"Alt+1","Камера 3D","Вид сверху для контактов, проводов и измерений",spatial:true);
        Add("SceneFront",Key.D2,Alt,"Alt+2","Камера 3D","Вид спереди для проверки высоты деталей и выводов",spatial:true);
        Add("SceneIso",Key.D3,Alt,"Alt+3","Камера 3D","Изометрия для обзора сборки",spatial:true);
        Add("SceneObj",Key.O,Ctrl|Alt,"Ctrl+Alt+O","Экспорт","Экспорт геометрии видимых объектов в OBJ",spatial:true);
        Add("ZoomIn",Key.OemPlus,0,"=","Вид","Увеличить масштаб вокруг центра холста",true);
        Add("ZoomIn",Key.OemPlus,Shift,"+","Вид","Увеличить масштаб",true);
        Add("ZoomIn",Key.Add,0,"Num +","Вид","Увеличить масштаб",true);
        Add("ZoomOut",Key.OemMinus,0,"−","Вид","Уменьшить масштаб вокруг центра холста",true);
        Add("ZoomOut",Key.Subtract,0,"Num −","Вид","Уменьшить масштаб",true);
        Add("Check",Key.F5,0,"F5","Расчёты","Проверить схему (ERC)");
        Add("Calculate",Key.F6,0,"F6","Расчёты","Рассчитать цепь DC");
        Add("Calculator",Key.K,Ctrl,"Ctrl+K","Расчёты","Открыть калькулятор");
        Add("RunSketch",Key.B,Ctrl|Shift,"Ctrl+Shift+B","Симуляция","Запустить или остановить учебный скетч",text:true);
        Add("SimulationPanel",Key.I,Ctrl|Shift,"Ctrl+Shift+I","Симуляция","Открыть «Параметры симуляции»",text:true);
        Add("Theme",Key.T,Ctrl|Shift,"Ctrl+Shift+T","Вид","Переключить тему");
        Add("NextTab",Key.Tab,Ctrl,"Ctrl+Tab","Навигация","Следующая вкладка",text:true);
        Add("PreviousTab",Key.Tab,Ctrl|Shift,"Ctrl+Shift+Tab","Навигация","Предыдущая вкладка",text:true);
        var tabs = new[] { "Макет", "Схема", "Код", "Микросхема", "3D" };
        for(var i=0;i<tabs.Length;i++)Add("Tab"+i,(Key)((int)Key.D1+i),Ctrl,"Ctrl+"+(i+1),"Навигация",tabs[i],text:true);
        Add("Png",Key.P,Ctrl|Alt,"Ctrl+Alt+P","Экспорт","Экспорт PNG активного вида");
        Add("Svg",Key.S,Ctrl|Alt,"Ctrl+Alt+S","Экспорт","Экспорт SVG схемы");
        Add("Bom",Key.B,Ctrl|Alt,"Ctrl+Alt+B","Экспорт","Экспорт ведомости CSV");
        Code("CodeFind",Key.F,Ctrl,"Ctrl+F","Найти текст");
        Code("CodeReplace",Key.H,Ctrl,"Ctrl+H","Найти и заменить текст");
        Code("CodeLine",Key.G,Ctrl,"Ctrl+G","Перейти к строке");
        Code("CodeFindNext",Key.F3,0,"F3","Найти следующее совпадение");
        Code("CodeFindPrevious",Key.F3,Shift,"Shift+F3","Найти предыдущее совпадение");
        Code("CodeCompletion",Key.Space,Ctrl,"Ctrl+Space","Вызвать подсказки",true);
        Code("CodeSignatureHelp",Key.Space,Ctrl|Shift,"Ctrl+Shift+Space","Показать параметры вызова",true);
        Code("CodeFormat",Key.T,Ctrl,"Ctrl+T","Выровнять отступы скетча",true);
        Code("CodeDuplicateLine",Key.D,Ctrl,"Ctrl+D","Дублировать строку или выделенный блок строк",true);
        Code("CodeMoveLineUp",Key.Up,Alt,"Alt+↑","Переместить строки вверх",true);
        Code("CodeMoveLineDown",Key.Down,Alt,"Alt+↓","Переместить строки вниз",true);
        Code("CodeDeleteLine",Key.K,Ctrl|Shift,"Ctrl+Shift+K","Удалить текущую или выделенные строки",true);
        Code("CodeToggleComment",Key.OemQuestion,Ctrl,"Ctrl+/","Добавить или снять комментарий //",true);
        Code("CheckSketch",Key.F7,0,"F7","Проверить структуру и команды скетча");
        Code("ShowSerial",Key.F8,0,"F8","Открыть монитор Serial");
        return list.AsReadOnly();
    }
    public static ShortcutBinding? Resolve(Key key,ModifierKeys modifiers,bool editingText,bool canvasFocused)=>
        Bindings.FirstOrDefault(b=>b.Key==key&&b.Modifiers==modifiers&&b.MatchesContext(editingText,canvasFocused,false,false));
    public static string Hint(string id)
    {var items=Bindings.Where(b=>b.Id==id).ToArray();return items.Length==0 ? "" : items[0].Description+" · "+string.Join(" / ",items.Select(b=>b.Keys))+(items[0].CanvasOnly?" (на холсте)":"");}
}
