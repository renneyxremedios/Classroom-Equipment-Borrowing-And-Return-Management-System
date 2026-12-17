using System.Drawing;

namespace EquipmentProgress;

public sealed class LoginForm : Form
{
    private readonly IEquipmentStore db;
    private readonly bool initialSetup;
    public Administrator? SignedIn { get; private set; }
    // Account fields share the same input styles as the other forms.
    private readonly TextBox username = Ui.Text();
    private readonly TextBox displayName = Ui.Text();
    private readonly TextBox password = Ui.Text();
    private readonly TextBox confirmation = Ui.Text();

    public LoginForm(IEquipmentStore database)
    {
        db = database;
        initialSetup = db.NeedsAdmin;

        Text = "Classroom Equipment | Login";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(540, 560);
        Size = new Size(760, 620);
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(241, 245, 249);

        // Top banner replaces the side-by-side split layout.
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = Ui.Navy,
            Padding = new Padding(24, 14, 24, 14)
        };
        var headerText = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Ui.Navy
        };
        headerText.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerText.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        headerText.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        headerText.Controls.Add(new Label
        {
            Text = "CLASSROOM EQUIPMENT",
            Font = new Font("Segoe UI", 17, FontStyle.Bold),
            ForeColor = Color.White,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomCenter
        }, 0, 0);
        headerText.Controls.Add(new Label
        {
            Text = "Borrowing and Return Management System",
            Font = new Font("Segoe UI", 10),
            ForeColor = Color.FromArgb(203, 218, 236),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopCenter
        }, 0, 1);
        header.Controls.Add(headerText);

        var accent = new Panel
        {
            Dock = DockStyle.Top,
            Height = 4,
            BackColor = Ui.Blue
        };

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            BackColor = Color.White
        };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(224, 232, 240));
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };
        footer.Controls.Add(new Label
        {
            Text = "",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = Ui.Gray,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        });

        var backdrop = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(241, 245, 249),
            AutoScroll = true,
            AutoScrollMargin = new Size(20, 20)
        };

        // Centered white card for the login inputs.
        var card = new Panel
        {
            BackColor = Color.White,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(1)
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(214, 224, 236));
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var form = new TableLayoutPanel
        {
            Location = new Point(1, 1),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Color.White,
            Padding = new Padding(32, 26, 32, 28),
            Margin = Padding.Empty
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));

        int row = 0;
        void AddRow(Control control)
        {
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.Controls.Add(control, 0, row++);
        }

        void AddField(string caption, TextBox input, string placeholder, bool isPassword = false)
        {
            AddRow(new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Ui.Navy,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            });

            input.PlaceholderText = placeholder;
            input.UseSystemPasswordChar = isPassword;
            input.Font = new Font("Segoe UI", 10.5f);
            input.BorderStyle = BorderStyle.FixedSingle;
            input.Dock = DockStyle.Top;
            input.Margin = new Padding(0, 0, 0, 14);
            AddRow(input);
        }

        AddRow(new Label
        {
            Text = initialSetup ? "Create administrator" : "Sign in",
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = Ui.Navy,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        });
        AddRow(new Label
        {
            Text = initialSetup
                ? "First launch: create your login."
                : "Enter your credentials to open the workspace.",
            ForeColor = Ui.Gray,
            AutoSize = true,
            MaximumSize = new Size(360, 0),
            Margin = new Padding(0, 0, 0, 20)
        });

        AddField("Username", username, "Enter username");
        if (initialSetup) AddField("Full name", displayName, "Enter full name");
        AddField("Password", password, "Enter password", isPassword: true);
        if (initialSetup) AddField("Confirm password", confirmation, "Re-enter password", isPassword: true);

        var showPassword = new CheckBox
        {
            Text = "Show password",
            AutoSize = true,
            ForeColor = Ui.Gray,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 0, 0, 18)
        };
        showPassword.CheckedChanged += (_, _) =>
        {
            bool hide = !showPassword.Checked;
            password.UseSystemPasswordChar = hide;
            confirmation.UseSystemPasswordChar = hide;
        };
        AddRow(showPassword);

        var submit = Ui.Button(initialSetup ? "Create admin account" : "Sign in");
        submit.AutoSize = false;
        submit.Dock = DockStyle.Top;
        submit.Height = 42;
        submit.Margin = new Padding(0, 2, 0, initialSetup ? 12 : 0);
        submit.Click += (_, _) => Submit();
        AddRow(submit);

        if (initialSetup)
        {
            AddRow(new Label
            {
                Text = "Use at least 8 characters. There is no default password.",
                ForeColor = Ui.Gray,
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                MaximumSize = new Size(360, 0),
                Margin = Padding.Empty
            });
        }

        card.Controls.Add(form);
        backdrop.Controls.Add(card);

        void CenterCard()
        {
            int x = Math.Max(20, (backdrop.ClientSize.Width - card.Width) / 2);
            int y = Math.Max(20, (backdrop.ClientSize.Height - card.Height) / 2);
            card.Location = new Point(x, y);
        }

        backdrop.Resize += (_, _) => CenterCard();
        card.Resize += (_, _) => CenterCard();
        Load += (_, _) => CenterCard();

        Controls.Add(backdrop);
        Controls.Add(footer);
        Controls.Add(accent);
        Controls.Add(header);
        AcceptButton = submit;
    }

    private void Submit()
    {
        try
        {
            if (initialSetup)
            {
                if (password.Text != confirmation.Text)
                    throw new ArgumentException("The two passwords do not match.");
                db.CreateAdmin(username.Text, displayName.Text, password.Text);
                MessageBox.Show(this, "Administrator created. Please sign in.",
                    "Setup complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                SignedIn = db.Login(username.Text, password.Text)
                    ?? throw new InvalidOperationException("Incorrect username or password.");
            }
            DialogResult = DialogResult.OK;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Sign-in problem",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
