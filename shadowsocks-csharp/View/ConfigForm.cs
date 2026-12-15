using Shadowsocks.Controller;
using Shadowsocks.Model;
using Shadowsocks.Properties;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Shadowsocks.View
{
    public partial class ConfigForm : Form
    {
        private ShadowsocksController controller;

        // this is a copy of configuration that we are working on
        private Configuration _modifiedConfiguration;
        private int _lastSelectedIndex = -1;

        private bool isChange = false;

        // пресеты плагинов: 0 — нет, 1..3 — известные, 4 — свой файл
        private const int PluginPresetNone = 0;
        private const int PluginPresetCustom = 4;
        private static readonly string[] PluginPresetFiles = { null, "ck-client.exe", "v2ray-plugin.exe", "xray-plugin.exe", null };
        private bool _pluginComboUpdating;
        private string _pluginValue = string.Empty;

        private class EncryptionMethod
        {
            public readonly string name;
            public readonly bool deprecated;

            // Edit here to add/delete encryption method displayed in UI
            private static string[] inuseMethod = new string[]
            {
                "none",
                "plain",
                "aes-256-gcm",
                "aes-192-gcm",
                "aes-128-gcm",
                "chacha20-ietf-poly1305",
                "xchacha20-ietf-poly1305",
            };
            public static EncryptionMethod[] AllMethods
            {
                get
                {
                    if (!init) Init();
                    return allMethods;
                }
            }
            private static bool init = false;
            private static EncryptionMethod[] allMethods;
            private static Dictionary<string, EncryptionMethod> methodByName = new Dictionary<string, EncryptionMethod>();
            private static void Init()
            {
                var all = new List<EncryptionMethod>();

                all.AddRange(inuseMethod.Select(i => new EncryptionMethod(i, false)));

                allMethods = all.ToArray();
                foreach (var item in all)
                {
                    methodByName[item.name] = item;
                }
                init = true;
            }

            public static EncryptionMethod GetMethod(string name)
            {
                if (!init) Init();
                bool success = methodByName.TryGetValue(name, out EncryptionMethod method);
                if (!success)
                {
                    string defaultMethod = Server.DefaultMethod;
                    MessageBox.Show(I18N.GetString("Encryption method {0} not exist, will replace with {1}", name, defaultMethod), I18N.GetString("SS-Client"));
                    return methodByName[defaultMethod];
                }
                return method;
            }

            private EncryptionMethod(string name, bool deprecated)
            {
                this.name = name;
                this.deprecated = deprecated;
            }

            public override string ToString()
            {
                return deprecated ? $"{name} ({I18N.GetString("deprecated")})" : name;
            }
        }

        public ConfigForm(ShadowsocksController controller)
        {
            Font = SystemFonts.MessageBoxFont;
            InitializeComponent();
            EncryptionSelect.Items.AddRange(EncryptionMethod.AllMethods);

            PerformLayout();

            UpdateTexts();
            InitializePluginSelector();
            SetupValueChangedListeners();
            Icon = Icon.FromHandle(Resources.ssw128.GetHicon());

            this.controller = controller;
            controller.ConfigChanged += Controller_ConfigChanged;

            LoadCurrentConfiguration();
        }

        private void UpdateTexts()
        {
            I18N.TranslateForm(this);
            toolTip1.SetToolTip(PortableModeCheckBox, I18N.GetString("Restart required"));
        }

        private void SetupValueChangedListeners()
        {
            IPTextBox.TextChanged += ConfigValueChanged;
            ProxyPortTextBox.TextChanged += ConfigValueChanged;
            PasswordTextBox.TextChanged += ConfigValueChanged;
            EncryptionSelect.SelectedIndexChanged += ConfigValueChanged;
            PluginComboBox.TextChanged += PluginComboBox_TextChanged;
            PluginComboBox.SelectedIndexChanged += PluginComboBox_SelectedIndexChanged;
            PluginArgumentsTextBox.TextChanged += ConfigValueChanged;
            PluginOptionsTextBox.TextChanged += ConfigValueChanged;
            RemarksTextBox.TextChanged += ConfigValueChanged;
            TimeoutTextBox.TextChanged += ConfigValueChanged;
            PortableModeCheckBox.CheckedChanged += ConfigValueChanged;
            ServerPortTextBox.TextChanged += ConfigValueChanged;
        }

        private void Controller_ConfigChanged(object sender, EventArgs e)
        {
            LoadCurrentConfiguration();
        }

        private void ConfigValueChanged(object sender, EventArgs e)
        {
            isChange = true;
            ApplyButton.Enabled = true;
        }

        private bool ValidateAndSaveSelectedServerDetails(bool isSave = false, bool isCopy = false)
        {
            try
            {
                if (_lastSelectedIndex == -1 || _lastSelectedIndex >= _modifiedConfiguration.configs.Count)
                {
                    return true;
                }

                bool verify = GetServerDetailsFromUI(out Server server, isSave, isCopy);

                if (server != null)
                {
                    if (isSave || isCopy)
                        Configuration.CheckServer(server);

                    _modifiedConfiguration.configs[_lastSelectedIndex] = server;
                }
                return verify;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
            return false;
        }

        private bool GetServerDetailsFromUI(out Server server, bool isSave = false, bool isCopy = false)
        {
            server = null;

            bool? checkIP = false;
            bool? checkPort = false;
            bool? checkPassword = false;
            bool? checkTimeout = false;

            if ((checkIP = CheckIPTextBox(out string address, isSave, isCopy)).GetValueOrDefault(false) && address != null
                    && (checkPort = CheckServerPortTextBox(out int? addressPort, isSave, isCopy)).GetValueOrDefault(false) && addressPort.HasValue
                        && (checkPassword = CheckPasswordTextBox(out string serverPassword, isSave, isCopy)).GetValueOrDefault(false) && serverPassword != null
                            && (checkTimeout = CheckTimeoutTextBox(out int? timeout, isSave, isCopy)).GetValueOrDefault(false) && timeout.HasValue)
            {
                server = new Server()
                {
                    server = address,
                    server_port = addressPort.Value,
                    password = serverPassword,
                    method = ((EncryptionMethod)EncryptionSelect.SelectedItem).name,
                    plugin = GetPluginValue(),
                    plugin_opts = PluginOptionsTextBox.Text,
                    plugin_args = PluginArgumentsTextBox.Text,
                    remarks = RemarksTextBox.Text,
                    timeout = timeout.Value,
                    group = GroupTextBox.Text
                };

                return true;
            }

            if (checkIP == null || checkPort == null || checkTimeout == null)
            {
                _modifiedConfiguration.configs.RemoveAt(_lastSelectedIndex);
                ServersListBox.SelectedIndexChanged -= ServersListBox_SelectedIndexChanged;

                int lastIndex = ServersListBox.SelectedIndex;

                LoadServerNameListToUI(_modifiedConfiguration);

                _lastSelectedIndex = (ServersListBox.SelectedIndex = (_lastSelectedIndex == ServersListBox.Items.Count ? lastIndex : lastIndex - 1));

                ServersListBox.SelectedIndexChanged += ServersListBox_SelectedIndexChanged;
                return true;
            }
            else
                return false;
        }

        #region GetServerDetailsFromUI Check

        private bool? CheckIPTextBox(out string address, bool isSave, bool isCopy)
        {
            address = null;
            string outAddress;
            if (Uri.CheckHostName(outAddress = IPTextBox.Text.Trim()) == UriHostNameType.Unknown)
            {
                if (!isSave && !isCopy && ServersListBox.Items.Count > 1 && I18N.GetString("New server").Equals(ServersListBox.Items[_lastSelectedIndex].ToString()))
                {
                    DialogResult result = MessageBox.Show(I18N.GetString("Whether to discard unconfigured servers"), I18N.GetString("Operation failure"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.OK)
                        return null;
                }
                else if (isChange && !isSave && !isCopy)
                {
                    var result = MessageBox.Show(I18N.GetString("Invalid server address, Cannot automatically save or discard changes"), I18N.GetString("Auto save failed"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.Cancel)
                        return false;
                    else
                    {
                        address = _modifiedConfiguration.configs[_lastSelectedIndex].server;
                        return true;
                    }
                }
                else
                {
                    MessageBox.Show(I18N.GetString("Invalid server address"), I18N.GetString("Operation failure"));
                    IPTextBox.Focus();
                }
                return false;
            }
            else
            {
                address = outAddress;
            }
            return true;
        }

        private bool? CheckServerPortTextBox(out int? addressPort, bool isSave, bool isCopy)
        {
            addressPort = null;
            if (!int.TryParse(ServerPortTextBox.Text, out int outaddressPort))
            {
                if (!isSave && !isCopy && ServersListBox.Items.Count > 1 && I18N.GetString("New server").Equals(ServersListBox.Items[_lastSelectedIndex].ToString()))
                {
                    DialogResult result = MessageBox.Show(I18N.GetString("Whether to discard unconfigured servers"), I18N.GetString("Operation failure"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.OK)
                        return null;
                }
                else if (isChange && !isSave && !isCopy)
                {
                    var result = MessageBox.Show(I18N.GetString("Illegal port number format, Cannot automatically save or discard changes"), I18N.GetString("Auto save failed"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.Cancel)
                        return false;
                    else
                    {
                        addressPort = _modifiedConfiguration.configs[_lastSelectedIndex].server_port;
                        return true;
                    }
                }
                else
                {
                    MessageBox.Show(I18N.GetString("Illegal port number format"), I18N.GetString("Operation failure"));
                    ServerPortTextBox.Focus();
                }
                return false;
            }
            else
            {
                addressPort = outaddressPort;
            }
            return true;
        }

        private bool? CheckPasswordTextBox(out string password, bool isSave, bool isCopy)
        {
            password = null;
            string outPassword;
            if (string.IsNullOrWhiteSpace(outPassword = PasswordTextBox.Text))
            {
                if (!isSave && !isCopy && ServersListBox.Items.Count > 1 && I18N.GetString("New server").Equals(ServersListBox.Items[_lastSelectedIndex].ToString()))
                {
                    DialogResult result = MessageBox.Show(I18N.GetString("Whether to discard unconfigured servers"), I18N.GetString("Operation failure"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.OK)
                        return null;
                }
                else if (isChange && !isSave && !isCopy)
                {
                    var result = MessageBox.Show(I18N.GetString("Password can not be blank, Cannot automatically save or discard changes"), I18N.GetString("Auto save failed"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.Cancel)
                        return false;
                    else
                    {
                        password = _modifiedConfiguration.configs[_lastSelectedIndex].password;
                        return true;
                    }
                }
                else
                {
                    MessageBox.Show(I18N.GetString("Password can not be blank"), I18N.GetString("Operation failure"));
                    PasswordTextBox.Focus();
                }
                return false;
            }
            else
            {
                password = outPassword;
            }
            return true;
        }

        private bool? CheckTimeoutTextBox(out int? timeout, bool isSave, bool isCopy)
        {
            timeout = null;
            if (!int.TryParse(TimeoutTextBox.Text, out int outTimeout))
            {
                if (!isSave && !isCopy && ServersListBox.Items.Count > 1 && I18N.GetString("New server").Equals(ServersListBox.Items[_lastSelectedIndex].ToString()))
                {
                    DialogResult result = MessageBox.Show(I18N.GetString("Whether to discard unconfigured servers"), I18N.GetString("Operation failure"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.OK)
                        return null;
                }
                else if (isChange && !isSave && !isCopy)
                {
                    var result = MessageBox.Show(I18N.GetString("Illegal timeout format, Cannot automatically save or discard changes"), I18N.GetString("Auto save failed"), MessageBoxButtons.OKCancel);

                    if (result == DialogResult.Cancel)
                        return false;
                    else
                    {
                        timeout = _modifiedConfiguration.configs[_lastSelectedIndex].timeout;
                        return true;
                    }
                }
                else
                {
                    MessageBox.Show(I18N.GetString("Illegal timeout format"), I18N.GetString("Operation failure"));
                    TimeoutTextBox.Focus();
                }
                return false;
            }
            else
            {
                timeout = outTimeout;
            }
            return true;
        }

        #endregion

        private void LoadSelectedServerDetails()
        {
            if (ServersListBox.SelectedIndex >= 0 && ServersListBox.SelectedIndex < _modifiedConfiguration.configs.Count)
            {
                Server server = _modifiedConfiguration.configs[ServersListBox.SelectedIndex];
                SetServerDetailsToUI(server);
            }
        }

        private void SetServerDetailsToUI(Server server)
        {
            IPTextBox.Text = server.server;
            ServerPortTextBox.Text = server.server_port.ToString();
            PasswordTextBox.Text = server.password;
            EncryptionSelect.SelectedItem = EncryptionMethod.GetMethod(server.method ?? Server.DefaultMethod);
            SetPluginValue(server.plugin);
            PluginOptionsTextBox.Text = server.plugin_opts;
            PluginArgumentsTextBox.Text = server.plugin_args;

            bool showPluginArgInput = !string.IsNullOrEmpty(server.plugin_args);
            NeedPluginArgCheckBox.Checked = showPluginArgInput;
            ShowHidePluginArgInput(showPluginArgInput);

            RemarksTextBox.Text = server.remarks;
            TimeoutTextBox.Text = server.timeout.ToString();

            GroupTextBox.Text = server.group;

            isChange = false;
        }

        private void ShowHidePluginArgInput(bool show)
        {
            PluginArgumentsTextBox.Visible = show;
            PluginArgumentsLabel.Visible = show;
        }

        private void LoadServerNameListToUI(Configuration configuration)
        {
            ServersListBox.Items.Clear();
            foreach (Server server in configuration.configs)
            {
                ServersListBox.Items.Add(server.ToString());
            }
        }

        private void LoadCurrentConfiguration()
        {
            _modifiedConfiguration = controller.GetCurrentConfiguration();
            LoadServerNameListToUI(_modifiedConfiguration);

            _lastSelectedIndex = _modifiedConfiguration.index;
            if (_lastSelectedIndex < 0 || _lastSelectedIndex >= ServersListBox.Items.Count)
            {
                _lastSelectedIndex = 0;
            }

            ServersListBox.SelectedIndex = _lastSelectedIndex;
            UpdateButtons();
            LoadSelectedServerDetails();

            ProxyPortTextBox.Text = _modifiedConfiguration.localPort.ToString();
            PortableModeCheckBox.Checked = _modifiedConfiguration.portableMode;

            ApplyButton.Enabled = false;
        }

        private bool SaveValidConfiguration()
        {
            if (!ValidateAndSaveSelectedServerDetails(isSave: true))
            {
                return false;
            }

            int localPort = int.Parse(ProxyPortTextBox.Text);
            Configuration.CheckLocalPort(localPort);
            _modifiedConfiguration.localPort = localPort;

            _modifiedConfiguration.portableMode = PortableModeCheckBox.Checked;

            controller.SaveServers(_modifiedConfiguration.configs, _modifiedConfiguration.localPort, _modifiedConfiguration.portableMode);
            // SelectedIndex remains valid
            // We handled this in event handlers, e.g. Add/DeleteButton, SelectedIndexChanged
            // and move operations
            controller.SelectServerIndex(ServersListBox.SelectedIndex);
            return true;
        }

        private void ConfigForm_KeyDown(object sender, KeyEventArgs e)
        {
            // Sometimes the users may hit enter key by mistake, and the form will close without saving entries.

            if (e.KeyCode == Keys.Enter)
            {
                SaveValidConfiguration();
            }
        }

        private void ServersListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!ServersListBox.CanSelect)
            {
                return;
            }
            if (_lastSelectedIndex == ServersListBox.SelectedIndex)
            {
                // we are moving back to oldSelectedIndex or doing a force move
                return;
            }
            if (!ValidateAndSaveSelectedServerDetails())
            {
                // why this won't cause stack overflow?
                ServersListBox.SelectedIndex = _lastSelectedIndex;
                return;
            }
            if (_lastSelectedIndex >= 0 && _lastSelectedIndex < _modifiedConfiguration.configs.Count)
            {
                ServersListBox.Items[_lastSelectedIndex] = _modifiedConfiguration.configs[_lastSelectedIndex].ToString();
            }
            UpdateButtons();
            LoadSelectedServerDetails();
            _lastSelectedIndex = ServersListBox.SelectedIndex;
        }

        private void AddButton_Click(object sender, EventArgs e)
        {
            if (ValidateAndSaveSelectedServerDetails(isSave: true))
            {
                Configuration.AddDefaultServerOrServer(_modifiedConfiguration);
                LoadServerNameListToUI(_modifiedConfiguration);
                _lastSelectedIndex = (ServersListBox.SelectedIndex = _modifiedConfiguration.configs.Count - 1);
            }
        }

        private void DuplicateButton_Click(object sender, EventArgs e)
        {
            if (ValidateAndSaveSelectedServerDetails(isCopy: true))
            {
                Server currServer = _modifiedConfiguration.configs[_lastSelectedIndex];
                Configuration.AddDefaultServerOrServer(_modifiedConfiguration, currServer, _lastSelectedIndex + 1);
                LoadServerNameListToUI(_modifiedConfiguration);
                _lastSelectedIndex = (ServersListBox.SelectedIndex = (_lastSelectedIndex + 1));
            }
        }

        private void DeleteButton_Click(object sender, EventArgs e)
        {
            _modifiedConfiguration.configs.RemoveAt(_lastSelectedIndex);

            if (_modifiedConfiguration.configs.Count == 0)
            {
                Configuration.AddDefaultServerOrServer(_modifiedConfiguration);
            }

            LoadServerNameListToUI(_modifiedConfiguration);
            ServersListBox.SelectedIndexChanged -= ServersListBox_SelectedIndexChanged;

            _lastSelectedIndex = (ServersListBox.SelectedIndex = (_lastSelectedIndex >= _modifiedConfiguration.configs.Count ? (_modifiedConfiguration.configs.Count - 1) : _lastSelectedIndex));

            ServersListBox.SelectedIndexChanged += ServersListBox_SelectedIndexChanged;
            LoadSelectedServerDetails();

            UpdateButtons();
        }

        private void UpdateButtons()
        {
            DeleteButton.Enabled = (ServersListBox.Items.Count > 0);
            MoveUpButton.Enabled = (ServersListBox.SelectedIndex > 0);
            MoveDownButton.Enabled = (ServersListBox.SelectedIndex < ServersListBox.Items.Count - 1);
        }

        private void MoveUpButton_Click(object sender, EventArgs e)
        {
            if (ServersListBox.SelectedIndex > 0)
            {
                MoveConfigItem(-1);  // -1 means move backward
            }
        }

        private void MoveDownButton_Click(object sender, EventArgs e)
        {
            if (ServersListBox.SelectedIndex < ServersListBox.Items.Count - 1)
            {
                MoveConfigItem(+1);  // +1 means move forward
            }
        }

        private void MoveConfigItem(int step)
        {
            var server = _modifiedConfiguration.configs[_lastSelectedIndex];
            var newIndex = _lastSelectedIndex + step;

            _modifiedConfiguration.configs.RemoveAt(_lastSelectedIndex);
            _modifiedConfiguration.configs.Insert(newIndex, server);

            ServersListBox.BeginUpdate();

            LoadServerNameListToUI(_modifiedConfiguration);

            _lastSelectedIndex = newIndex;
            ServersListBox.SelectedIndex = newIndex;
            ServersListBox.EndUpdate();

            UpdateButtons();
        }

        private void OKButton_Click(object sender, EventArgs e)
        {
            if (SaveValidConfiguration())
            {
                Close();
            }
        }

        private void CancelButton_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void ApplyButton_Click(object sender, EventArgs e)
        {
            SaveValidConfiguration();
        }

        private void ConfigForm_Shown(object sender, EventArgs e)
        {
            // до создания окна ComboBox не сохраняет текст, заданный при загрузке, — обновляем после показа
            RefreshPluginText();
            IPTextBox.Focus();
        }

        private void ConfigForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            controller.ConfigChanged -= Controller_ConfigChanged;
        }

        private void ShowPasswdCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            PasswordTextBox.UseSystemPasswordChar = !ShowPasswdCheckBox.Checked;
        }

        private void UsePluginArgCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            ShowHidePluginArgInput(NeedPluginArgCheckBox.Checked);
        }

        private void EncryptionSelect_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        #region Plugin selector

        private void InitializePluginSelector()
        {
            _pluginComboUpdating = true;
            PluginComboBox.Items.Clear();
            PluginComboBox.Items.Add(I18N.GetString("None"));
            PluginComboBox.Items.Add("Cloak (ck-client.exe)");
            PluginComboBox.Items.Add("v2ray (v2ray-plugin.exe)");
            PluginComboBox.Items.Add("Xray (xray-plugin.exe)");
            PluginComboBox.Items.Add(I18N.GetString("Other file..."));
            PluginComboBox.SelectedIndex = PluginPresetNone;
            _pluginComboUpdating = false;

            toolTip1.SetToolTip(PluginComboBox, I18N.GetString("Pick a plugin from the list or choose its file"));
        }

        /// <summary>Показывает в поле текущее значение плагина и подсвечивает подходящий пресет.</summary>
        private void SetPluginValue(string plugin)
        {
            _pluginValue = NormalizePluginValue(plugin);
            RefreshPluginText();
        }

        /// <summary>
        /// Приводит значение к виду, пригодному для запуска: пустая строка — «Нет»,
        /// подпись пресета из списка («Cloak (ck-client.exe)») — имя файла.
        /// </summary>
        private static string NormalizePluginValue(string plugin)
        {
            plugin = plugin ?? string.Empty;
            if (plugin.Length == 0)
            {
                return string.Empty;
            }
            int preset = DetectPluginPreset(plugin);
            if (preset > PluginPresetNone && preset < PluginPresetCustom &&
                plugin.IndexOf('\\') < 0 && plugin.IndexOf('/') < 0 &&
                !plugin.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                // в старых конфигах могла сохраниться подпись пункта списка вместо имени файла
                return PluginPresetFiles[preset];
            }
            return plugin;
        }

        /// <summary>
        /// Переносит _pluginValue в поле. ComboBox при смене SelectedIndex сам подставляет
        /// текст пункта, поэтому текст ставим после и только когда окно уже создано.
        /// </summary>
        private void RefreshPluginText()
        {
            _pluginComboUpdating = true;
            try
            {
                PluginComboBox.SelectedIndex = DetectPluginPreset(_pluginValue);
                // пустое значение показываем как пункт «Нет», иначе поле выглядит незаполненным
                PluginComboBox.Text = string.IsNullOrEmpty(_pluginValue)
                    ? I18N.GetString("None")
                    : _pluginValue;
            }
            finally
            {
                _pluginComboUpdating = false;
            }
        }

        /// <summary>Значение плагина для сохранения: _pluginValue, а не текст ComboBox с подписью пункта.</summary>
        private string GetPluginValue()
        {
            return NormalizePluginValue(_pluginValue);
        }

        private static int DetectPluginPreset(string plugin)
        {
            if (string.IsNullOrWhiteSpace(plugin))
            {
                return PluginPresetNone;
            }
            string name = Path.GetFileName(plugin).ToLowerInvariant();
            if (name.Contains("ck-client"))
            {
                return 1;
            }
            if (name.Contains("v2ray"))
            {
                return 2;
            }
            if (name.Contains("xray"))
            {
                return 3;
            }
            return PluginPresetCustom;
        }

        private void PluginComboBox_TextChanged(object sender, EventArgs e)
        {
            if (_pluginComboUpdating)
            {
                return;
            }
            string text = PluginComboBox.Text;
            // подпись выбранного пункта списка (например, «Cloak (ck-client.exe)») — не значение плагина
            if (PluginComboBox.SelectedIndex >= 0 &&
                PluginComboBox.SelectedIndex < PluginComboBox.Items.Count &&
                string.Equals(text, PluginComboBox.Items[PluginComboBox.SelectedIndex].ToString(), StringComparison.Ordinal))
            {
                return;
            }
            _pluginValue = text;
            ConfigValueChanged(sender, e);
        }

        private void PluginComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_pluginComboUpdating)
            {
                return;
            }

            switch (PluginComboBox.SelectedIndex)
            {
                case PluginPresetNone:
                    SetPluginValue(string.Empty);
                    break;
                case PluginPresetCustom:
                    {
                        string picked = PickPluginFile(null);
                        SetPluginValue(string.IsNullOrEmpty(picked) ? _pluginValue : picked);
                        break;
                    }
                default:
                    // известный плагин: предлагаем файл с ожидаемым именем, при отмене оставляем это имя
                    SetPluginValue(PickPluginFile(PluginPresetFiles[PluginComboBox.SelectedIndex]));
                    break;
            }

            // ComboBox после обработчика может вернуть текст выбранного пункта —
            // показываем значение плагина ещё раз, когда выбор обработан до конца
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke((Action)RefreshPluginText);
            }
        }

        /// <summary>
        /// Открывает выбор файла плагина. При отмене возвращает defaultExe (для пресета)
        /// или пустую строку (для «свой файл»), чтобы не затирать уже введённое значение.
        /// </summary>
        private string PickPluginFile(string defaultExe)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = I18N.GetString("Choose plugin program");
                dialog.Filter = I18N.GetString("Programs") + " (*.exe)|*.exe|" + I18N.GetString("All files") + " (*.*)|*.*";
                dialog.InitialDirectory = Application.StartupPath;
                dialog.CheckFileExists = false;
                if (!string.IsNullOrEmpty(defaultExe))
                {
                    dialog.FileName = defaultExe;
                }
                else if (!string.IsNullOrWhiteSpace(_pluginValue))
                {
                    dialog.FileName = _pluginValue;
                }

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return defaultExe ?? string.Empty;
                }

                string full = Path.GetFullPath(dialog.FileName);
                // файл рядом с программой храним без пути — пакет остаётся переносимым
                if (string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(Application.StartupPath),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFileName(full);
                }
                return full;
            }
        }

        #endregion
    }
}
