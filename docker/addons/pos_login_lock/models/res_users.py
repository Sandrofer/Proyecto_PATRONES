from odoo import api, fields, models
from odoo.exceptions import AccessError

MAX_ATTEMPTS = 3


class ResUsers(models.Model):
    _inherit = 'res.users'

    pos_failed_attempts = fields.Integer('Intentos fallidos en el POS', readonly=True, copy=False)
    pos_login_blocked = fields.Boolean('Bloqueado en el POS', readonly=True, copy=False)

    # La API informa cada intento de login. Devuelve True si el usuario está bloqueado.
    @api.model
    def pos_login_attempt(self, login, success):
        if not self.env.user.has_group('pos_login_lock.group_pos_login_lock'):
            raise AccessError('No tiene permiso para registrar intentos de inicio de sesión.')

        user = self.sudo().search([('login', '=', login)], limit=1)
        # No se bloquean los administradores ni el usuario de integración que llama.
        if not user or user.id == self.env.uid or user.has_group('base.group_system'):
            return False

        if success:
            # Un acierto reinicia el contador, pero no desbloquea.
            if not user.pos_login_blocked:
                user.pos_failed_attempts = 0
            return user.pos_login_blocked

        # Suma en una sola instrucción para no perder intentos simultáneos.
        user.flush_recordset(['pos_failed_attempts', 'pos_login_blocked'])
        self.env.cr.execute(
            """
            UPDATE res_users
               SET pos_failed_attempts = COALESCE(pos_failed_attempts, 0) + 1,
                   pos_login_blocked = COALESCE(pos_login_blocked, FALSE)
                                       OR COALESCE(pos_failed_attempts, 0) + 1 >= %s
             WHERE id = %s
         RETURNING pos_login_blocked
            """,
            (MAX_ATTEMPTS, user.id),
        )
        blocked = self.env.cr.fetchone()[0]
        user.invalidate_recordset(['pos_failed_attempts', 'pos_login_blocked'])
        return blocked

    # Botón "Desbloquear POS" de la ficha del usuario.
    def action_pos_unlock(self):
        if not self.env.user.has_group('base.group_system'):
            raise AccessError('Solo un administrador puede desbloquear usuarios.')
        self.sudo().write({'pos_login_blocked': False, 'pos_failed_attempts': 0})
