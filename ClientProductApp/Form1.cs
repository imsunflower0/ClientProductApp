using System;
using System.Data;
using System.Windows.Forms;
using System.Data.SqlClient;
using ClientProductApp.Data;
using ClientProductApp.Models;
using System.Data.Entity;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace ClientProductApp
{
    public partial class Form1 : Form
    {
        BindingSource bsClient, bsProduct;

        // === LAB 4 - Caching ===
        private readonly IMemoryCache _cache;
        private int cacheHitCount = 0;
        private int cacheMissCount = 0;

        public Form1()
        {
            InitializeComponent();
            _cache = new MemoryCache(new MemoryCacheOptions());
            UpdateRecordPosition();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            UpdateRecordPosition();
        }

        private void UpdateRecordPosition()
        {
            if (bsClient != null && bsClient.Count > 0)
            {
                lblRecordPosition.Text = "Record " + bsClient.Position + " of " + (bsClient.Count - 1);
            }
            else
            {
                lblRecordPosition.Text = "Record 0 of 0";
            }
        }

        private void UpdateDataGridViewSelection()
        {
            if (dgvClients != null && bsClient != null && bsClient.Count > 0 && bsClient.Position >= 0)
            {
                dgvClients.ClearSelection();
                if (bsClient.Position < dgvClients.Rows.Count)
                {
                    dgvClients.Rows[bsClient.Position].Selected = true;
                }
                UpdateRecordPosition();
            }
        }

        // === LAB 4 - Eager Loading (rezolvare N+1) ===
        private void LoadAllContacts()
        {
            using (var context = new AppDbContext())
            {
                var contacts = context.Contacts
                    .Include(c => c.Products)
                    .ToList();

                txtFirstName.DataBindings.Clear();
                txtLastName.DataBindings.Clear();

                var bindingList = new System.ComponentModel.BindingList<Contact>(contacts);
                bsClient = new BindingSource(bindingList, null);
                dgvClients.DataSource = bsClient;

                txtFirstName.DataBindings.Add("Text", bsClient, "FirstName");
                txtLastName.DataBindings.Add("Text", bsClient, "LastName");

                if (bsClient.Count > 0)
                {
                    var firstContact = (Contact)bsClient.Current;
                    txtClientId.Text = firstContact.Id.ToString();
                    LoadProductsForContact(firstContact.Id);
                }

                UpdateDataGridViewSelection();
            }
        }

        private void LoadProductsForContact(int contactId)
        {
            if (bsClient != null && bsClient.Current != null)
            {
                var contact = (Contact)bsClient.Current;
                var products = contact.Products.ToList();

                bsProduct = new BindingSource();
                bsProduct.DataSource = products;
                dgvProducts.DataSource = bsProduct;
            }
        }

        // === LAB 4 - Demonstrarea problemei N+1 ===
        private void DemonstrateNPlusOneProblem()
        {
            var sw = Stopwatch.StartNew();
            int queryCount = 0;

            using (var context = new AppDbContext())
            {
                var contacts = context.Contacts.ToList();
                queryCount++;

                foreach (var contact in contacts)
                {
                    var products = context.Products.Where(p => p.ContactId == contact.Id).ToList();
                    queryCount++;
                }
            }
            sw.Stop();

            MessageBox.Show($"===== PROBLEMA N+1 DEMONSTRATĂ =====\n\n" +
                           $"Număr contacte: {bsClient?.Count ?? 0}\n" +
                           $"Număr total interogări: {queryCount}\n" +
                           $"Timp execuție: {sw.ElapsedMilliseconds} ms\n\n" +
                           $"SOLUȚIE: Folosiți Include() pentru Eager Loading!",
                           "N+1 Query Demo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // BUTON DISPLAY
        private void btnDisplay_Click(object sender, EventArgs e)
        {
            try
            {
                string serverName = txtServerName.Text.Trim();
                if (string.IsNullOrEmpty(serverName))
                {
                    MessageBox.Show("Introduceți numele serverului!", "Eroare");
                    return;
                }

                cacheHitCount = 0;
                cacheMissCount = 0;
                UpdateCacheStatsDisplay();

                LoadAllContacts();
                MessageBox.Show("Date încărcate cu Entity Framework 6!\n" +
                               "Se folosește Eager Loading (o singură interogare).\n" +
                               "Apăsați 'Demo N+1' pentru a vedea problema!",
                               "Succes", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare la încărcare: {ex.Message}", "Eroare");
            }
        }

        private void btnDemoNPlusOne_Click(object sender, EventArgs e)
        {
            DemonstrateNPlusOneProblem();
        }

        // NAVIGARE
        private void btnFirst_Click(object sender, EventArgs e)
        {
            if (bsClient != null && bsClient.Count > 0)
            {
                bsClient.MoveFirst();
                UpdateDataGridViewSelection();
                if (bsClient.Current != null)
                {
                    var contact = (Contact)bsClient.Current;
                    txtClientId.Text = contact.Id.ToString();
                    LoadProductsForContactWithCache(contact.Id);
                }
            }
        }

        private void btnPrevious_Click(object sender, EventArgs e)
        {
            if (bsClient != null && bsClient.Count > 0 && bsClient.Position > 0)
            {
                bsClient.MovePrevious();
                UpdateDataGridViewSelection();
                if (bsClient.Current != null)
                {
                    var contact = (Contact)bsClient.Current;
                    txtClientId.Text = contact.Id.ToString();
                    LoadProductsForContactWithCache(contact.Id);
                }
            }
        }

        private void btnNext_Click(object sender, EventArgs e)
        {
            if (bsClient != null && bsClient.Count > 0 && bsClient.Position < bsClient.Count - 1)
            {
                bsClient.MoveNext();
                UpdateDataGridViewSelection();
                if (bsClient.Current != null)
                {
                    var contact = (Contact)bsClient.Current;
                    txtClientId.Text = contact.Id.ToString();
                    LoadProductsForContactWithCache(contact.Id);
                }
            }
        }

        private void btnLast_Click(object sender, EventArgs e)
        {
            if (bsClient != null && bsClient.Count > 0)
            {
                bsClient.MoveLast();
                UpdateDataGridViewSelection();
                if (bsClient.Current != null)
                {
                    var contact = (Contact)bsClient.Current;
                    txtClientId.Text = contact.Id.ToString();
                    LoadProductsForContactWithCache(contact.Id);
                }
            }
        }

        // === LAB 4 - Caching ===
        private void LoadProductsForContactWithCache(int contactId)
        {
            string cacheKey = $"products_contact_{contactId}";

            if (_cache.TryGetValue(cacheKey, out List<Product> cachedProducts))
            {
                cacheHitCount++;
                UpdateCacheStatsDisplay();

                bsProduct = new BindingSource();
                bsProduct.DataSource = cachedProducts;
                dgvProducts.DataSource = bsProduct;
                return;
            }

            cacheMissCount++;
            UpdateCacheStatsDisplay();

            using (var context = new AppDbContext())
            {
                var products = context.Products
                    .Where(p => p.ContactId == contactId)
                    .ToList();

                _cache.Set(cacheKey, products, TimeSpan.FromMinutes(5));

                bsProduct = new BindingSource();
                bsProduct.DataSource = products;
                dgvProducts.DataSource = bsProduct;
            }
        }

        private void InvalidateContactCache(int contactId)
        {
            string cacheKey = $"products_contact_{contactId}";
            _cache.Remove(cacheKey);
        }

        private void UpdateCacheStatsDisplay()
        {
            double hitRate = (cacheHitCount + cacheMissCount) > 0
                ? (double)cacheHitCount / (cacheHitCount + cacheMissCount) * 100
                : 0;
            lblCacheStats.Text = $"Cache Hits: {cacheHitCount} | Miss: {cacheMissCount} | Rate: {hitRate:F1}%";
        }

        // CRUD CONTACTE
        private void btnAddContact_Click(object sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtFirstName.Text) || string.IsNullOrWhiteSpace(txtLastName.Text))
                {
                    MessageBox.Show("Introduceți numele și prenumele!", "Avertisment");
                    return;
                }

                var newContact = new Contact
                {
                    FirstName = txtFirstName.Text.Trim(),
                    LastName = txtLastName.Text.Trim()
                };

                using (var context = new AppDbContext())
                {
                    context.Contacts.Add(newContact);
                    context.SaveChanges();
                }

                MessageBox.Show("Contact adăugat cu succes!", "Succes");
                LoadAllContacts();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        private void btnUpdateContact_Click(object sender, EventArgs e)
        {
            try
            {
                if (bsClient.Current == null)
                {
                    MessageBox.Show("Selectați un contact din listă!", "Avertisment");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtFirstName.Text) || string.IsNullOrWhiteSpace(txtLastName.Text))
                {
                    MessageBox.Show("Introduceți numele și prenumele!", "Avertisment");
                    return;
                }

                var contact = (Contact)bsClient.Current;
                contact.FirstName = txtFirstName.Text.Trim();
                contact.LastName = txtLastName.Text.Trim();

                using (var context = new AppDbContext())
                {
                    context.Entry(contact).State = System.Data.Entity.EntityState.Modified;
                    context.SaveChanges();
                }

                InvalidateContactCache(contact.Id);

                MessageBox.Show("Contact actualizat cu succes!", "Succes");
                LoadAllContacts();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        private void btnDeleteContact_Click(object sender, EventArgs e)
        {
            try
            {
                if (bsClient.Current == null)
                {
                    MessageBox.Show("Selectați un contact din listă!", "Avertisment");
                    return;
                }

                DialogResult result = MessageBox.Show(
                    "Sigur doriți să ștergeți acest contact?\nToate produsele asociate vor fi șterse!",
                    "Confirmare", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    var contact = (Contact)bsClient.Current;

                    using (var context = new AppDbContext())
                    {
                        var contactToDelete = context.Contacts
                            .Include(c => c.Products)
                            .FirstOrDefault(c => c.Id == contact.Id);

                        if (contactToDelete != null)
                        {
                            context.Products.RemoveRange(contactToDelete.Products);
                            context.Contacts.Remove(contactToDelete);
                            context.SaveChanges();
                        }
                    }

                    InvalidateContactCache(contact.Id);

                    MessageBox.Show("Contact șters cu succes!", "Succes");
                    LoadAllContacts();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        // CRUD PRODUSE
        private void btnAddProduct_Click(object sender, EventArgs e)
        {
            try
            {
                if (bsClient.Current == null)
                {
                    MessageBox.Show("Selectați un client din lista de clienți!", "Avertisment");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtPName.Text))
                {
                    MessageBox.Show("Introduceți numele produsului!", "Avertisment");
                    return;
                }

                if (!int.TryParse(txtQuantity.Text, out int quantity))
                {
                    MessageBox.Show("Cantitatea trebuie să fie un număr întreg!", "Avertisment");
                    return;
                }

                if (!decimal.TryParse(txtPrice.Text, out decimal price))
                {
                    MessageBox.Show("Prețul trebuie să fie un număr!", "Avertisment");
                    return;
                }

                var contact = (Contact)bsClient.Current;
                var newProduct = new Product
                {
                    Name = txtPName.Text.Trim(),
                    Quantity = quantity,
                    Price = price,
                    ContactId = contact.Id
                };

                using (var context = new AppDbContext())
                {
                    context.Products.Add(newProduct);
                    context.SaveChanges();
                }

                InvalidateContactCache(contact.Id);

                MessageBox.Show("Produs adăugat cu succes!", "Succes");
                LoadProductsForContactWithCache(contact.Id);
                txtPName.Clear();
                txtQuantity.Clear();
                txtPrice.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        private void btnUpdateProduct_Click(object sender, EventArgs e)
        {
            try
            {
                if (bsClient.Current == null)
                {
                    MessageBox.Show("Selectați un client din lista de clienți!", "Avertisment");
                    return;
                }

                if (dgvProducts.CurrentRow == null)
                {
                    MessageBox.Show("Selectați un produs din lista de produse!", "Avertisment");
                    return;
                }

                var selectedProduct = dgvProducts.CurrentRow.DataBoundItem as Product;
                if (selectedProduct == null)
                {
                    MessageBox.Show("Selectați un produs valid!", "Avertisment");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtPName.Text))
                {
                    MessageBox.Show("Introduceți numele produsului!", "Avertisment");
                    return;
                }

                if (!int.TryParse(txtQuantity.Text, out int quantity))
                {
                    MessageBox.Show("Cantitatea trebuie să fie un număr întreg!", "Avertisment");
                    return;
                }

                if (!decimal.TryParse(txtPrice.Text, out decimal price))
                {
                    MessageBox.Show("Prețul trebuie să fie un număr!", "Avertisment");
                    return;
                }

                using (var context = new AppDbContext())
                {
                    var product = context.Products.Find(selectedProduct.Id);
                    if (product != null)
                    {
                        product.Name = txtPName.Text.Trim();
                        product.Quantity = quantity;
                        product.Price = price;
                        context.SaveChanges();
                    }
                }

                var contact = (Contact)bsClient.Current;
                InvalidateContactCache(contact.Id);

                MessageBox.Show("Produs actualizat cu succes!", "Succes");
                LoadProductsForContactWithCache(contact.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        private void btnDeleteProduct_Click(object sender, EventArgs e)
        {
            try
            {
                if (bsClient.Current == null)
                {
                    MessageBox.Show("Selectați un client din lista de clienți!", "Avertisment");
                    return;
                }

                if (dgvProducts.CurrentRow == null)
                {
                    MessageBox.Show("Selectați un produs din lista de produse!", "Avertisment");
                    return;
                }

                var selectedProduct = dgvProducts.CurrentRow.DataBoundItem as Product;
                if (selectedProduct == null)
                {
                    MessageBox.Show("Selectați un produs valid!", "Avertisment");
                    return;
                }

                DialogResult result = MessageBox.Show(
                    "Sigur doriți să ștergeți acest produs?",
                    "Confirmare", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    using (var context = new AppDbContext())
                    {
                        var product = context.Products.Find(selectedProduct.Id);
                        if (product != null)
                        {
                            context.Products.Remove(product);
                            context.SaveChanges();
                        }
                    }

                    var contact = (Contact)bsClient.Current;
                    InvalidateContactCache(contact.Id);

                    MessageBox.Show("Produs șters cu succes!", "Succes");
                    LoadProductsForContactWithCache(contact.Id);
                    txtPName.Clear();
                    txtQuantity.Clear();
                    txtPrice.Clear();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Eroare: {ex.Message}", "Eroare");
            }
        }

        private void dgvClients_SelectionChanged(object sender, EventArgs e)
        {
            if (bsClient != null && bsClient.Current != null && txtClientId != null)
            {
                var contact = (Contact)bsClient.Current;
                txtClientId.Text = contact.Id.ToString();
                LoadProductsForContactWithCache(contact.Id);
                UpdateRecordPosition();
            }
        }

        private void dgvProducts_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvProducts.CurrentRow != null && dgvProducts.CurrentRow.DataBoundItem != null)
            {
                var product = dgvProducts.CurrentRow.DataBoundItem as Product;
                if (product != null)
                {
                    txtPName.Text = product.Name;
                    txtQuantity.Text = product.Quantity.ToString();
                    txtPrice.Text = product.Price.ToString();
                }
            }
        }

        // === LAB 4 - TEST CONNECTION POOLING ===
        private void btnTestPooling_Click(object sender, EventArgs e)
        {
            string connString = $@"Data Source={txtServerName.Text.Trim()};Initial Catalog=LabDB;Integrated Security=True;TrustServerCertificate=true;";

            if (string.IsNullOrEmpty(txtServerName.Text.Trim()))
            {
                MessageBox.Show("Introduceți numele serverului!", "Eroare");
                return;
            }

            string connStringNoPool = connString + "Pooling=false;";
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
            {
                using (var conn = new SqlConnection(connStringNoPool))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT 1";
                        cmd.ExecuteScalar();
                    }
                }
            }
            sw.Stop();
            long timeNoPool = sw.ElapsedMilliseconds;

            sw.Restart();
            for (int i = 0; i < 100; i++)
            {
                using (var conn = new SqlConnection(connString))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT 1";
                        cmd.ExecuteScalar();
                    }
                }
            }
            sw.Stop();
            long timeWithPool = sw.ElapsedMilliseconds;

            MessageBox.Show($"===== REZULTATE TEST CONNECTION POOLING =====\n\n" +
                           $"1. Fără pooling (100 conexiuni): {timeNoPool} ms\n" +
                           $"2. Cu pooling (100 conexiuni): {timeWithPool} ms\n" +
                           $"3. Îmbunătățire: {timeNoPool - timeWithPool} ms\n" +
                           $"4. Procent: {(double)(timeNoPool - timeWithPool) / timeNoPool * 100:F1}% mai rapid",
                           "Rezultate Test Pooling", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // === LAB 4 - Operații în masă ===
        private void btnMassUpdate_Click(object sender, EventArgs e)
        {
            TestMassUpdateOperations();
        }

        private void TestMassUpdateOperations(int testCount = 1000)
        {
            EnsureTestData(testCount);

            var results = new StringBuilder();
            results.AppendLine("===== TEST OPERAȚII ÎN MASĂ =====");
            results.AppendLine($"Test cu {testCount} înregistrări");
            results.AppendLine();

            var sw = Stopwatch.StartNew();
            using (var context = new AppDbContext())
            {
                var products = context.Products.Take(testCount).ToList();
                foreach (var product in products)
                {
                    product.Price = product.Price * 1.1m;
                    context.Entry(product).State = System.Data.Entity.EntityState.Modified;
                }
                context.SaveChanges();
            }
            sw.Stop();
            results.AppendLine($"1. Actualizări individuale: {sw.ElapsedMilliseconds} ms");

            sw.Restart();
            using (var context = new AppDbContext())
            {
                context.Database.ExecuteSqlCommand(
                    "UPDATE Product SET Price = Price * 1.1 WHERE Pid IN (SELECT TOP " + testCount + " Pid FROM Product)");
            }
            sw.Stop();
            results.AppendLine($"2. Interogare actualizare în masă: {sw.ElapsedMilliseconds} ms");

            sw.Restart();
            using (var context = new AppDbContext())
            {
                var products = context.Products.Take(testCount).ToList();
                int batchSize = 50;
                for (int i = 0; i < products.Count; i++)
                {
                    products[i].Price = products[i].Price * 1.1m;
                    context.Entry(products[i]).State = System.Data.Entity.EntityState.Modified;

                    if ((i + 1) % batchSize == 0 || i == products.Count - 1)
                    {
                        context.SaveChanges();
                    }
                }
            }
            sw.Stop();
            results.AppendLine($"3. Actualizări batch (size 50): {sw.ElapsedMilliseconds} ms");
            results.AppendLine();
            results.AppendLine("=== CONCLUZIE ===");
            results.AppendLine("Actualizarea în masă (SQL direct) este cea mai rapidă.");
            results.AppendLine("Batch update oferă compromis între performanță și flexibilitate.");

            MessageBox.Show(results.ToString(), "Rezultate Operații în Masă",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void EnsureTestData(int count)
        {
            using (var context = new AppDbContext())
            {
                int existingCount = context.Products.Count();
                if (existingCount < count)
                {
                    int toAdd = count - existingCount;
                    for (int i = 0; i < toAdd; i++)
                    {
                        context.Products.Add(new Product
                        {
                            Name = $"Test Product {i}",
                            Quantity = i % 100,
                            Price = 100 + (i % 900),
                            ContactId = 1
                        });
                    }
                    context.SaveChanges();
                }
            }
        }

        // === LAB 4 - Prepared Statements ===
        private void btnPreparedStmtTest_Click(object sender, EventArgs e)
        {
            TestPreparedStatements();
        }

        private void TestPreparedStatements()
        {
            var results = new StringBuilder();
            results.AppendLine("===== TEST PREPARED STATEMENTS =====");
            results.AppendLine();

            var sw = Stopwatch.StartNew();
            using (var context = new AppDbContext())
            {
                for (int i = 1; i <= 1000; i++)
                {
                    var sql = "SELECT Pid, PName, Quantity, Price, Cid FROM Product WHERE Pid = @p0";
                    var row = context.Database.SqlQuery<ProductDto>(sql, i).FirstOrDefault();
                }
            }
            sw.Stop();
            results.AppendLine($"A. Fără reutilizare statement: {sw.ElapsedMilliseconds} ms");

            sw.Restart();
            using (var context = new AppDbContext())
            {
                for (int i = 1; i <= 1000; i++)
                {
                    var product = context.Products.Find(i % 100 + 1);
                }
            }
            sw.Stop();
            results.AppendLine($"B. Cu reutilizare statement (Find): {sw.ElapsedMilliseconds} ms");

            results.AppendLine();
            results.AppendLine($"Îmbunătățire: Prepared statements sunt mai rapide.");

            MessageBox.Show(results.ToString(), "Rezultate Prepared Statements",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // === LAB 4 - Paginare Offset ===
        private void btnOffsetPaging_Click(object sender, EventArgs e)
        {
            TestOffsetPaging();
        }

        private void TestOffsetPaging()
        {
            var results = new StringBuilder();
            results.AppendLine("===== TEST OFFSET PAGINATION =====");

            using (var context = new AppDbContext())
            {
                int totalRecords = context.Products.Count();
                int pageSize = 10;
                int totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);

                var swFirst = Stopwatch.StartNew();
                var firstPage = context.Products.OrderBy(p => p.Id).Skip(0).Take(pageSize).ToList();
                swFirst.Stop();

                int middlePage = totalPages / 2;
                var swMiddle = Stopwatch.StartNew();
                var middlePageData = context.Products.OrderBy(p => p.Id).Skip(middlePage * pageSize).Take(pageSize).ToList();
                swMiddle.Stop();

                var swLast = Stopwatch.StartNew();
                var lastPage = context.Products.OrderBy(p => p.Id).Skip((totalPages - 1) * pageSize).Take(pageSize).ToList();
                swLast.Stop();

                results.AppendLine($"Total înregistrări: {totalRecords}");
                results.AppendLine($"Dimensiune pagină: {pageSize}");
                results.AppendLine($"Prima pagină: {swFirst.ElapsedMilliseconds} ms");
                results.AppendLine($"Pagina mijlocie (pag. {middlePage}): {swMiddle.ElapsedMilliseconds} ms");
                results.AppendLine($"Ultima pagină: {swLast.ElapsedMilliseconds} ms");
                results.AppendLine();
                results.AppendLine("NOTĂ: Offset pagination devine lentă la pagini mari!");
            }

            MessageBox.Show(results.ToString(), "Offset Pagination Results",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // === LAB 4 - Paginare Keyset ===
        private void btnKeysetPaging_Click(object sender, EventArgs e)
        {
            TestKeysetPaging();
        }

        private void TestKeysetPaging()
        {
            var results = new StringBuilder();
            results.AppendLine("===== TEST KEYSET PAGINATION (Cursor-based) =====");

            using (var context = new AppDbContext())
            {
                int totalRecords = context.Products.Count();
                int pageSize = 10;
                int totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);

                var swFirst = Stopwatch.StartNew();
                var firstPage = context.Products.OrderBy(p => p.Id).Take(pageSize).ToList();
                swFirst.Stop();

                int lastId = firstPage.Last().Id;
                var swMiddle = Stopwatch.StartNew();
                for (int i = 0; i < totalPages / 2; i++)
                {
                    var page = context.Products.Where(p => p.Id > lastId).OrderBy(p => p.Id).Take(pageSize).ToList();
                    if (page.Any()) lastId = page.Last().Id;
                }
                swMiddle.Stop();

                results.AppendLine($"Total înregistrări: {totalRecords}");
                results.AppendLine($"Dimensiune pagină: {pageSize}");
                results.AppendLine($"Prima pagină: {swFirst.ElapsedMilliseconds} ms");
                results.AppendLine($"Pagina mijlocie: {swMiddle.ElapsedMilliseconds} ms");
                results.AppendLine();
                results.AppendLine("AVANTAJ: Keyset pagination este constant rapid!");
            }

            MessageBox.Show(results.ToString(), "Keyset Pagination Results",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}