using System;
using System.Drawing;
using System.Windows.Forms;

namespace MovieLibrary;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MovieLibraryStudent");
            Directory.CreateDirectory(folder);
            var db = new Database(Path.Combine(folder, "app.db"));
            if (db.MovieCount() == 0)
            {
                var accessFile = Path.Combine(AppContext.BaseDirectory, "Data", "movies.accdb");
                try
                {
                    if (!File.Exists(accessFile)) throw new FileNotFoundException("Не найдена база Access.", accessFile);
                    db.ImportAccess(accessFile);
                }
                catch (Exception ex)
                {
                    var message = "Не удалось загрузить фильмы из Access: " + ex.Message;
                    if (MessageBox.Show(message + "\n\nВыбрать экспортированный CSV вручную?", "Загрузка фильмов", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        using var dlg = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
                        if (dlg.ShowDialog() == DialogResult.OK) db.ImportCsv(dlg.FileName);
                    }
                }
            }
            Application.Run(new AppForm(db));
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка приложения", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

public sealed class AppForm : Form
{
    private readonly Database db;
    private long userId;
    private readonly Panel content = new() { Dock = DockStyle.Fill, Padding = new Padding(14), BackColor = Color.FromArgb(247,249,253) };
    private readonly FlowLayoutPanel nav = new() { Dock = DockStyle.Top, Height = 58, Padding = new Padding(10), BackColor = Color.White };
    private readonly Color accent = Color.FromArgb(70, 96, 205);
    private DataGridView? grid;
    private Label? countLabel;
    private List<Movie> allMovies = new();
    private Filter activeFilter = Filter.Empty;
    private readonly CheckedListBox genreList = new() { Width = 200, Height = 225, CheckOnClick = true };
    private readonly TextBox fromYear = new() { Width = 90, PlaceholderText = "От года" };
    private readonly TextBox toYear = new() { Width = 90, PlaceholderText = "До года" };
    private readonly TextBox fromMinutes = new() { Width = 90, PlaceholderText = "От минут" };
    private readonly TextBox toMinutes = new() { Width = 90, PlaceholderText = "До минут" };
    public AppForm(Database database)
    {
        db = database;
        Text = "Библиотека фильмов";
        MinimumSize = new Size(920, 600);
        Size = new Size(1140, 740);
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(content);
        Controls.Add(nav);
        LoginScreen();
    }
    private Button Btn(string title, EventHandler click, int width = 145)
    {
        var b = new Button { Text = title, Width = width, Height = 36, BackColor = accent, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(3), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.Click += click;
        return b;
    }
    private Label Label(string value, int size = 10, bool bold = false) => new() { Text = value, AutoSize = true, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), Margin = new Padding(4,8,4,8) };
    private void Clear(bool showMenu)
    {
        content.Controls.Clear(); nav.Controls.Clear(); nav.Visible = showMenu;
        if (showMenu)
        {
            nav.Controls.Add(Btn("Библиотека", (_, _) => LibraryScreen()));
            nav.Controls.Add(Btn("Справка", (_, _) => ShowHelp()));
            nav.Controls.Add(Btn("Выход", (_, _) => { userId = 0; activeFilter = Filter.Empty; LoginScreen(); }));
        }
    }
    private void LoginScreen(bool register = false)
    {
        Clear(false);
        var panel = new FlowLayoutPanel { Width = 440, Height = register ? 350 : 285, BackColor = Color.White, Padding = new Padding(20), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        panel.Controls.Add(Label(register ? "Регистрация" : "Вход в библиотеку", 20, true));
        var login = new TextBox { Width = 365, PlaceholderText = "Логин (3–30 символов)" };
        var password = new TextBox { Width = 365, UseSystemPasswordChar = true, PlaceholderText = "Пароль (от 8 символов)" };
        var confirm = new TextBox { Width = 365, UseSystemPasswordChar = true, PlaceholderText = "Повторите пароль" };
        panel.Controls.Add(login); panel.Controls.Add(password);
        if (register) panel.Controls.Add(confirm);
        panel.Controls.Add(Btn(register ? "Зарегистрироваться" : "Войти", (_, _) =>
        {
            try
            {
                if (register)
                {
                    db.Register(login.Text, password.Text, confirm.Text);
                    MessageBox.Show("Аккаунт создан. Теперь войдите.");
                    LoginScreen();
                }
                else
                {
                    long? id = db.Login(login.Text, password.Text);
                    if (id is null) { MessageBox.Show("Неверный логин или пароль."); return; }
                    userId = id.Value;
                    LibraryScreen();
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }, 220));
        panel.Controls.Add(Btn(register ? "Назад ко входу" : "Создать аккаунт", (_, _) => LoginScreen(!register), 220));
        content.Controls.Add(panel);
        void Center(object? sender, EventArgs e) => panel.Location = new Point(Math.Max(0, (content.ClientSize.Width - panel.Width)/2), Math.Max(0, (content.ClientSize.Height - panel.Height)/2));
        content.Resize += Center;
        Center(null, EventArgs.Empty);
    }
    private DataGridView NewGrid()
    {
        var d = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White
        };
        d.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Название", DataPropertyName = "Title", FillWeight = 200 });
        d.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Год", DataPropertyName = "Year", FillWeight = 55 });
        d.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Мин", DataPropertyName = "Minutes", FillWeight = 55 });
        d.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Жанры", DataPropertyName = "Genres", FillWeight = 155 });
        // На ранних этапах ширина колонок подстраивается автоматически.
        // Защита от изменения размера таблицы при обновлении появится в полной версии.
        d.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Оценка", DataPropertyName = "RatingText", FillWeight = 95 });
        return d;
    }
    private void LibraryScreen()
    {
        try { allMovies = db.GetMovies(userId); }
        catch (Exception ex) { MessageBox.Show(ex.Message); return; }
        Clear(true);
        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var sidebar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(12), BackColor = Color.White
        };
        sidebar.Controls.Add(Label("Жанры", 11, true));
        genreList.Items.Clear();
        foreach (var g in db.GetGenres()) genreList.Items.Add(g, activeFilter.Genres.Contains(g));
        sidebar.Controls.Add(genreList);
        sidebar.Controls.Add(Label("Год выпуска"));
        var years = new FlowLayoutPanel { Width = 215, Height = 38, WrapContents = false };
        years.Controls.Add(fromYear); years.Controls.Add(toYear); sidebar.Controls.Add(years);
        sidebar.Controls.Add(Label("Длительность (мин)"));
        var minutes = new FlowLayoutPanel { Width = 215, Height = 38, WrapContents = false };
        minutes.Controls.Add(fromMinutes); minutes.Controls.Add(toMinutes); sidebar.Controls.Add(minutes);
        sidebar.Controls.Add(Btn("Применить", (_, _) =>
        {
            try
            {
                int? Parse(TextBox field, string name)
                {
                    if (string.IsNullOrWhiteSpace(field.Text)) return null;
                    if (!int.TryParse(field.Text, out int result)) throw new ArgumentException($"Поле «{name}» должно содержать целое число.");
                    return result;
                }
                int? Year(int? y) => y.HasValue ? Rules.ClampYear(y.Value, allMovies) : null;
                var candidate = new Filter(genreList.CheckedItems.Cast<string>().ToArray(),
                    Year(Parse(fromYear,"От года")), Year(Parse(toYear,"До года")),
                    Parse(fromMinutes,"От минут"), Parse(toMinutes,"До минут"));
                Rules.ValidateFilter(candidate);
                activeFilter = candidate;
                fromYear.Text = candidate.FromYear?.ToString() ?? "";
                toYear.Text = candidate.ToYear?.ToString() ?? "";
                RefreshLibrary();
            }
            catch(Exception ex) { MessageBox.Show(ex.Message,"Ошибка",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }, 190));
        sidebar.Controls.Add(Btn("Сбросить", (_, _) => { activeFilter = Filter.Empty; LibraryScreen(); }, 190));
        main.Controls.Add(sidebar,0,0);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute,50));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute,55));
        right.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        right.Controls.Add(Label("Каталог фильмов", 18, true), 0, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        countLabel = Label("");
        actions.Controls.Add(countLabel);
        actions.Controls.Add(Btn("❤️", (_, _) => RateSelected(1), 54));
        actions.Controls.Add(Btn("💔", (_, _) => RateSelected(-1), 54));

        right.Controls.Add(actions, 0, 1);
        grid = NewGrid();
        right.Controls.Add(grid, 0, 2);
        main.Controls.Add(right, 1, 0);
        content.Controls.Add(main);
        RefreshLibrary();
    }
    private sealed class MovieRow(Movie movie)
    {
        public Movie Movie => movie;
        public string Title => movie.Title;
        public int Year => movie.Year;
        public int Minutes => movie.Minutes;
        public string Genres => movie.Genres;
        public string RatingText => movie.Rating == 1 ? "♥ Нравится" : movie.Rating == -1 ? "✕ Не нравится" : "Нет оценки";
    }
    private void RefreshLibrary()
    {
        if (grid is null || countLabel is null) return;
        var found = allMovies.Where(m => Rules.Matches(m, activeFilter)).ToList();
        countLabel.Text = $"Найдено: {found.Count}";
        grid.DataSource = found.Select(m => new MovieRow(m)).ToList();
    }
    private void RateSelected(int rating)
    {
        if (grid?.CurrentRow?.DataBoundItem is not MovieRow row)
        {
            MessageBox.Show("Сначала выберите фильм."); return;
        }
        try { db.Rate(userId, row.Movie.Id, rating); LibraryScreen(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }

    private void ShowHelp()
    {
        Clear(true);
        content.Controls.Add(Label("Фильтруйте фильмы и ставьте оценки ❤️ и 💔. Повторное нажатие такой же оценки снимает её. Оценки сохраняются отдельно для каждого пользователя.", 11));
    }
}
