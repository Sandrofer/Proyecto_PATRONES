# Prepara Odoo 20 Community para el proyecto POS. Se puede ejecutar varias veces sin problema.
# Se ejecuta dentro de `odoo shell` (la variable `env` ya viene dada). Ver scripts/odoo-setup.ps1.
import base64
import io
import json
import uuid
from datetime import datetime, timedelta

from PIL import Image, ImageDraw

company = env.company
company.write({'name': 'Cafetería UTA'})


# Busca un registro con el filtro dado; si no existe lo crea y, si existe, lo actualiza (salvo update=False).
def find_or_create(model, domain, values, update=True):
    record = env[model].search(domain, limit=1)
    if not record:
        return env[model].create(values)
    if update:
        record.write(values)
    return record


# Genera una imagen PNG simple (color de fondo e iniciales) para los productos de ejemplo.
def product_image(color, label):
    img = Image.new('RGB', (128, 128), color)
    draw = ImageDraw.Draw(img)
    draw.text((64, 64), label, fill='white', anchor='mm', font_size=40)
    buffer = io.BytesIO()
    img.save(buffer, format='PNG')
    return base64.b64encode(buffer.getvalue()).decode()


# 1. Impuesto: IVA 15 %, no incluido en el precio.
tax = env['account.tax'].search([('type_tax_use', '=', 'sale'), ('amount', '=', 15), ('amount_type', '=', 'percent')], limit=1)
# Odoo prohíbe editar un impuesto cuando la sesión abierta del POS tiene órdenes sin contabilizar,
# así que solo se escribe cuando algo realmente difiere (el setup se puede repetir).
if tax.name != 'IVA 15%' or tax.price_include_override != 'tax_excluded':
    tax.write({'name': 'IVA 15%', 'price_include_override': 'tax_excluded'})

# 2. Diario de efectivo y método de pago en efectivo.
cash_journal = find_or_create('account.journal', [('code', '=', 'CSH1')],
                              {'name': 'Caja POS', 'type': 'cash', 'code': 'CSH1'}, update=False)
cash_method = find_or_create('pos.payment.method', [('name', '=', 'Efectivo')],
                             {'name': 'Efectivo', 'type': 'cash', 'journal_id': cash_journal.id}, update=False)

# 3. Productos. "Producto retirado" NO está disponible en el POS (prueba P04).
products_data = [
    ('CAF-01', 'Café americano', 1.50, True, '#6f4e37', 'CA'),
    ('JUG-01', 'Jugo de naranja natural', 2.25, True, '#e67e22', 'JN'),
    ('SAN-01', 'Sánduche de pollo', 3.75, True, '#c0392b', 'SP'),
    ('CRO-01', 'Croissant', 1.80, True, '#d4a017', 'CR'),
    ('RET-01', 'Producto retirado', 9.99, False, '#7f8c8d', 'X'),
    # 10 productos adicionales de la cafetería.
    ('CAF-02', 'Café con leche', 1.75, True, '#8d6e63', 'CL'),
    ('CAF-03', 'Capuchino', 2.25, True, '#a1887f', 'CP'),
    ('TE-01', 'Té helado', 1.60, True, '#27ae60', 'TH'),
    ('JUG-02', 'Jugo de mora', 2.00, True, '#8e44ad', 'JM'),
    ('SAN-02', 'Sánduche de jamón y queso', 3.25, True, '#e74c3c', 'SJ'),
    ('PAN-01', 'Pan de yuca', 0.90, True, '#f1c40f', 'PY'),
    ('PAS-01', 'Empanada de queso', 1.25, True, '#d35400', 'EQ'),
    ('POS-01', 'Brownie de chocolate', 2.10, True, '#5d4037', 'BR'),
    ('BEB-01', 'Agua mineral', 1.00, True, '#3498db', 'AG'),
    ('ENS-01', 'Ensalada de frutas', 2.80, True, '#e91e63', 'EF'),
]
products = {}
for code, name, price, in_pos, color, label in products_data:
    template = find_or_create('product.template', [('default_code', '=', code)], {
        'name': name,
        'default_code': code,
        'list_price': price,
        'type': 'consu',
        'is_storable': True,
        'sale_ok': True,
        'available_in_pos': in_pos,
        'taxes_id': [(6, 0, [tax.id])],
        'image_1920': product_image(color, label),
    })
    products[code] = template.product_variant_id

# Clientes de ejemplo: la API los busca por cédula (campo vat). Los 9 primeros dígitos son
# inventados y el décimo se calcula con el módulo 10, así que todas son cédulas válidas.
def cedula_valida(base9):
    total = 0
    for i, ch in enumerate(base9):
        d = int(ch) * (2 if i % 2 == 0 else 1)
        total += d - 9 if d > 9 else d
    return base9 + str((10 - total % 10) % 10)


customers_data = [
    ('170123456', 'María Fernanda Salazar'),
    ('180234567', 'Juan Carlos Pérez'),
    ('010345678', 'Ana Lucía Torres'),
    ('090456789', 'Luis Alberto Mendoza'),
    ('170567890', 'Carla Estefanía Vega'),
    ('180678901', 'Diego Sebastián Ruiz'),
    ('110789012', 'Paola Andrea Castro'),
    ('230890123', 'Andrés Felipe Morales'),
    ('060901234', 'Gabriela Alexandra Núñez'),
    ('171012345', 'Santiago Javier Paredes'),
]
for base, name in customers_data:
    find_or_create('res.partner', [('vat', '=', cedula_valida(base))],
                   {'name': name, 'vat': cedula_valida(base)})

# El producto interno "Service Fee" de Odoo no lo vende el cajero.
env['product.product'].search([('default_code', '=', 'FEE')]).product_tmpl_id.write({'available_in_pos': False})

# Stock inicial: 100 unidades de cada producto que tenga menos de 20.
warehouse = env['stock.warehouse'].search([('company_id', '=', company.id)], limit=1)
for code, product in products.items():
    if product.qty_available < 20:
        env['stock.quant'].with_context(inventory_mode=True).create({
            'product_id': product.id,
            'location_id': warehouse.lot_stock_id.id,
            'inventory_quantity': 100,
        }).action_apply_inventory()

# 4. Punto de venta.
config = find_or_create('pos.config', [('name', '=', 'Cafetería - Caja 1')], {
    'name': 'Cafetería - Caja 1',
    'payment_method_ids': [(6, 0, [cash_method.id])],
})

# 5. Usuario de integración (lo usa solo la API .NET) con permisos de usuario del POS.
groups_field = 'group_ids' if 'group_ids' in env['res.users']._fields else 'groups_id'
pos_user_group = env.ref('point_of_sale.group_pos_user')
stock_user_group = env.ref('stock.group_stock_user')
user = env['res.users'].with_context(active_test=False).search([('login', '=', 'pos_integration')], limit=1)
if not user:
    user = env['res.users'].create({
        'name': 'Integración API .NET',
        'login': 'pos_integration',
        'company_id': company.id,
        'company_ids': [(6, 0, [company.id])],
    })
# Creación de contactos: la API registra en Odoo a los clientes (identificados por cédula).
partner_manager_group = env.ref('base.group_partner_manager')
# Permiso de gestionar usuarios: la API archiva al cajero tras 3 contraseñas incorrectas.
user_admin_group = env.ref('base.group_erp_manager')
user.write({groups_field: [(4, pos_user_group.id), (4, stock_user_group.id), (4, partner_manager_group.id),
                           (4, user_admin_group.id)]})

# 6. Abre una sesión del POS si no hay ninguna.
session = env['pos.session'].search([('config_id', '=', config.id), ('state', '!=', 'closed')], limit=1)
if not session:
    session = env['pos.session'].create({'config_id': config.id, 'user_id': user.id})
if session.state == 'opening_control':
    session.set_opening_control(0, 'Apertura automática (setup)')

# 6b. Diez ventas de ejemplo (pagadas en efectivo) en la sesión abierta, con el mismo formato
#     que envía la API (pos.order.sync_from_ui). El uuid es fijo, así que no se duplican al repetir el setup.
sample_orders = [
    (None, [('CAF-01', 2), ('CRO-01', 1)]),
    (0, [('JUG-01', 1), ('SAN-01', 1)]),
    (1, [('CAF-02', 1), ('PAN-01', 3)]),
    (None, [('CAF-03', 2)]),
    (2, [('SAN-02', 2), ('BEB-01', 2)]),
    (3, [('POS-01', 1), ('CAF-01', 1)]),
    (None, [('ENS-01', 1), ('TE-01', 1)]),
    (4, [('PAS-01', 4)]),
    (5, [('JUG-02', 2), ('CRO-01', 2)]),
    (None, [('SAN-01', 3), ('BEB-01', 3)]),
]
now_utc = datetime.utcnow().strftime('%Y-%m-%d %H:%M:%S')
for n, (customer_index, items) in enumerate(sample_orders, start=1):
    order_uuid = str(uuid.uuid5(uuid.NAMESPACE_DNS, f'pos-sample-order-{n}'))
    if env['pos.order'].search([('uuid', '=', order_uuid)], limit=1):
        continue
    partner = None
    if customer_index is not None:
        partner = env['res.partner'].search([('vat', '=', cedula_valida(customers_data[customer_index][0]))], limit=1)
    lines, base_total = [], 0.0
    for code, qty in items:
        product = products[code]
        # Los importes los calcula el motor de impuestos de Odoo (redondea distinto que Python).
        amounts = tax.compute_all(product.list_price, currency=company.currency_id, quantity=qty)
        subtotal = amounts['total_excluded']
        subtotal_incl = amounts['total_included']
        base_total += subtotal
        lines.append([0, 0, {
            'product_id': product.id, 'full_product_name': product.name, 'qty': qty,
            'price_unit': product.list_price, 'discount': 0,
            'price_subtotal': subtotal, 'price_subtotal_incl': subtotal_incl,
            'tax_ids': [[6, 0, [tax.id]]],
        }])
    # Odoo calcula el impuesto de la orden sobre el subtotal global (no línea por línea).
    order_amounts = tax.compute_all(base_total, currency=company.currency_id, quantity=1)
    total = order_amounts['total_included']
    order_tax = total - order_amounts['total_excluded']
    env['pos.order'].sync_from_ui([{
        'uuid': order_uuid, 'session_id': session.id, 'state': 'paid', 'date_order': now_utc,
        'partner_id': partner.id if partner else False, 'user_id': user.id,
        'amount_tax': round(order_tax, 2), 'amount_total': total, 'amount_paid': total, 'amount_return': 0,
        'lines': lines,
        'payment_ids': [[0, 0, {'amount': total, 'payment_method_id': cash_method.id,
                                'payment_date': now_utc, 'name': 'Operador: setup'}]],
    }])

# 7. API key (el alcance 'rpc' lo exige JSON-2 en Odoo 20). Se genera una nueva en cada ejecución; las anteriores se revocan.
env['res.users.apikeys'].sudo().search([('user_id', '=', user.id), ('name', '=', 'pos-dotnet-api')]).unlink()
api_key = env['res.users.apikeys'].with_user(user)._generate('rpc', 'pos-dotnet-api', datetime.now() + timedelta(days=90))

# 8. Interfaz de Odoo en español (Ecuador) para el administrador y los contactos nuevos.
#    El usuario de integración se queda en inglés: la API nunca muestra textos de Odoo.
if not env['res.lang']._lang_get('es_EC'):
    env['res.lang']._activate_lang('es_EC')
    env['ir.module.module'].search([('state', '=', 'installed')])._update_translations(['es_EC'])
env.ref('base.user_admin').write({'lang': 'es_EC', 'tz': 'America/Guayaquil'})
company.partner_id.write({'lang': 'es_EC'})
env['ir.default'].set('res.partner', 'lang', 'es_EC')

# Se guardan los cambios y se imprime un JSON con los ids creados (lo lee odoo-setup.ps1).
env.cr.commit()

print('SETUP_RESULT=' + json.dumps({
    'database': env.cr.dbname,
    'pos_config_id': config.id,
    'pos_session_id': session.id,
    'pos_session_name': session.name,
    'pos_session_state': session.state,
    'cash_payment_method_id': cash_method.id,
    'tax_id': tax.id,
    'products': {code: p.id for code, p in products.items()},
    'integration_login': user.login,
    'api_key': api_key,
}))
